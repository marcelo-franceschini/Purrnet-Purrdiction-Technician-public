using System;
using System.Collections.Generic;
using System.Linq;
using CapsuleGame;
using PurrNet;
using PurrNet.Prediction;
using PurrNet.Transports;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class ControllerContractValidator : IPreprocessBuildWithReport
{
    public const string PrefabPath = "Assets/Game/Prefabs/PlayerCapsule.prefab";
    public int callbackOrder => 0;
    public void OnPreprocessBuild(BuildReport report) => ValidateLab();
    public static string[] AuthorityRuleErrors(NetworkRules rules,NetworkManager manager)
    {
        var errors=new List<string>();
        if(!rules)return new[]{"Explicit server authority rules required."};
        if(rules.ShouldIgnoreRequireServer())errors.Add("RPC server-origin checks cannot be bypassed.");
        if(rules.ShouldIgnoreRequireOwner())errors.Add("RPC ownership checks cannot be bypassed.");
        if(rules.CanTargetServerWithTargetRpc())errors.Add("Client-targeted RPCs cannot target the server.");
        if(rules.HasSpawnAuthority(manager,false))errors.Add("Ordinary network spawning must be server-only.");
        if(rules.ShouldSharePlayerCookiesWithPeers())errors.Add("Other players' reconnect cookies cannot be shared with clients.");
        return errors.ToArray();
    }

    public static string[] PrefabErrors(GameObject root)
    {
        var errors = new List<string>();
        if (!root) return new[] { "Player prefab missing." };
        var cc = root.GetComponent<CharacterController>();
        var motor = root.GetComponent<CapsuleMotor>();
        try
        {
            ControllerContract.ValidateCapsule(cc, motor ? motor.WorldMask : 0);
        }
        catch (Exception e)
        {
            errors.Add(e.Message);
        }
        var pose = root.GetComponent<PredictedTransform>();
        if (!motor || !pose || !root.GetComponent<CapsuleInputReader>() || !root.GetComponent<CapsulePawnView>())
            errors.Add("Player prefab requires motor, pose, input, and view components.");
        if (motor && motor.extrapolateInput) errors.Add("Motor closest-input extrapolation must be disabled.");
        if (root.GetComponentInChildren<Rigidbody>()) errors.Add("Capsule uses CharacterController, not Rigidbody.");
        if (pose)
        {
            var data = new SerializedObject(pose);
            var graphics = data.FindProperty("_graphics").objectReferenceValue as Transform;
            if (!graphics || graphics == root.transform || !graphics.IsChildOf(root.transform)) errors.Add("Predicted graphics must be an assigned child.");
            if (graphics && graphics.GetComponentsInChildren<Collider>(true).Length != 0) errors.Add("Graphics must contain no colliders.");
            if (!data.FindProperty("_characterControllerPatch").boolValue) errors.Add("Character Controller Patch is required.");
            if (!data.FindProperty("_interpolationSettings").objectReferenceValue) errors.Add("Interpolation settings missing.");
        }
        foreach (var identity in root.GetComponents<PredictedIdentity>())
        {
            var data = new SerializedObject(identity);
            if (data.FindProperty("_predictionPolicySource").intValue != 1 ||
                data.FindProperty("_predictionPolicy").intValue != (int)PredictionPolicy.PredictedIfOwned)
                errors.Add("Motor and pose must explicitly use PredictedIfOwned.");
        }
        return errors.ToArray();
    }

    public static void ValidateLab()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.path != ControllerSceneBuilder.ScenePath || SceneManager.sceneCount != 1)
            throw new InvalidOperationException("Validation requires only ControllerLab, in Edit Mode.");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        var errors = new List<string>(PrefabErrors(prefab));
        var networks = UnityEngine.Object.FindObjectsByType<NetworkManager>();
        var worlds = UnityEngine.Object.FindObjectsByType<PredictionManager>();
        if (networks.Length != 1 || worlds.Length != 1) errors.Add("Exactly one NetworkManager and PredictionManager are required.");
        if (networks.Length == 1)
        {
            var nm = networks[0];
            var udp = nm.GetComponent<UDPTransport>();
            var auth = nm.GetComponent<LocalLabAuthenticator>();
            var data = new SerializedObject(nm);
            if (!udp || udp.address != "127.0.0.1" || udp.serverPort != 5000 || udp.maxConnections != ControllerContract.MaxPlayers)
                errors.Add("Local lab UDP endpoint/capacity does not match the contract.");
            if (!auth || data.FindProperty("_authenticator").objectReferenceValue != auth) errors.Add("Explicit local admission is required.");
            if (!nm.networkRules || nm.networkRules.GetVersionMismatchBehaviour() != VersionMismatchBehaviour.Deny)
                errors.Add("Package version mismatch must deny admission.");
            errors.AddRange(AuthorityRuleErrors(nm.networkRules,nm));
            if (nm.tickRate != ControllerContract.TickRate) errors.Add("Network tick rate mismatch.");
            if (!nm.GetComponent<LabSessionBootstrap>()) errors.Add("Session bootstrap missing.");
            if (nm.startServerFlags != (StartFlags.Editor | StartFlags.ServerBuild) ||
                nm.startClientFlags != (StartFlags.Editor | StartFlags.Clone | StartFlags.ClientBuild)) errors
                    .Add("Startup roles do not match lab client/server policy.");
        }
        if (worlds.Length == 1)
        {
            var world = worlds[0];
            var data = new SerializedObject(world);
            int flags = (int)(BuiltInSystems.Physics3D | BuiltInSystems.Hierarchy | BuiltInSystems.Players | BuiltInSystems.Time);
            if (data.FindProperty("_builtInSystems").intValue != flags ||
                data.FindProperty("_physicsProvider").intValue != (int)PredictionPhysicsProvider.UnityPhysics3D)
                errors.Add("Prediction physics/built-ins mismatch.");
            if (data.FindProperty("_extrapolateMissingInputs").boolValue) errors.Add("Framework missing-input copying must be disabled.");
            if (data.FindProperty("_updateViewMode").intValue != (int)UpdateViewMode.LateUpdate) errors.Add("Camera requires the late prediction view pass.");
            var spawner = world.GetComponent<PredictedPlayerSpawner>();
            if (!spawner || spawner.playerPrefab != prefab) errors.Add("Predicted player spawner/prefab missing.");
            if (spawner)
            {
                var spawnData = new SerializedObject(spawner);
                if (!spawnData.FindProperty("_destroyOnDisconnect").boolValue) errors.Add("Pawn cleanup on disconnect must be enabled.");
                var points = spawnData.FindProperty("spawnPoints");
                if (points.arraySize != 1) errors.Add("Exactly one shared LabSpawn is required.");
                for (int i = 0; i < points.arraySize; i++)
                {
                    var point = points.GetArrayElementAtIndex(i).objectReferenceValue as Transform;
                    if (!point || point.position.y <= ControllerContract.KillPlane)
                    {
                        errors.Add("Invalid spawn point.");
                        continue;
                    }
                    if((point.position-ControllerContract.SharedSpawn).sqrMagnitude>.000001f)errors.Add("Shared spawn position differs from the contract.");
                    if (Physics.CheckCapsule(point.position + Vector3.up * ControllerContract.Radius,
                        point.position + Vector3.up * (ControllerContract.Height - ControllerContract.Radius),
                        ControllerContract.Radius - ControllerContract.Skin, ControllerContract.WorldMask, QueryTriggerInteraction.Ignore))
                        errors.Add($"Spawn {i + 1} is obstructed.");
                }
            }
            if (!world.predictedPrefabs || !world.predictedPrefabs.prefabs.Any(p => p.prefab == prefab && !p.pooled))
                errors.Add("Non-pooled predicted player must be registered.");
        }
        foreach (string name in new[] { "25 degree ramp", "40 degree ramp", "60 degree steep slope", "Ramp-backed stairs" })
        {
            var ramp = GameObject.Find(name);
            if (!ramp || !ramp.GetComponent<MeshCollider>() || !ramp.GetComponent<MeshCollider>().sharedMesh || ramp.GetComponent<BoxCollider>())
                errors.Add($"Continuous mesh collision missing: {name}.");
        }
        foreach (var root in scene.GetRootGameObjects())
            foreach (var collider in root.GetComponentsInChildren<Collider>(true))
                if (collider.name.StartsWith("Visual stair", StringComparison.Ordinal)) errors.Add("Visual stair treads must not have collision.");
        if (PlayerSettings.bundleVersion != ControllerContract.Release) errors.Add("Application release label is stale.");
        if (errors.Count != 0) throw new InvalidOperationException(string.Join("\n", errors));
    }
}
