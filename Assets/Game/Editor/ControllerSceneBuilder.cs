using System;
using CapsuleGame;
using PurrNet;
using PurrNet.Prediction;
using PurrNet.Transports;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ControllerSceneBuilder
{
    public const string ScenePath = "Assets/Game/Scenes/ControllerLab.unity";

    [MenuItem("Game/Build Controller Lab")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath))
            throw new InvalidOperationException("ControllerLab already exists; rebuild is intentionally not destructive.");
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Save or discard the current scene before building the lab.");
        foreach (var path in new[] { "Assets/Game/Config", "Assets/Game/Prefabs", "Assets/Game/Scenes", "Assets/Game/Materials" })
            System.IO.Directory.CreateDirectory(path);
        AssetDatabase.Refresh();

        var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var playerLayer = tags.FindProperty("layers").GetArrayElementAtIndex(8);
        if (!string.IsNullOrEmpty(playerLayer.stringValue) && playerLayer.stringValue != "Player")
            throw new InvalidOperationException("Layer 8 is already used. Configure a free Player layer explicitly.");
        playerLayer.stringValue = "Player";
        tags.ApplyModifiedPropertiesWithoutUndo();
        Physics.IgnoreLayerCollision(8, 8, true);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var floorMat = Material("Floor", new Color(.16f, .21f, .27f));
        var rampMat = Material("Ramps", new Color(.25f, .57f, .63f));
        var wallMat = Material("Obstacles", new Color(.43f, .49f, .57f));
        var playerMat = Material("Capsule", new Color(1, .6f, .22f));
        var marking = Material("Markings", new Color(.32f, .39f, .46f));

        var root = new GameObject("PlayerCapsule") { layer = 8 };
        var cc = root.AddComponent<CharacterController>();
        cc.height = 2;
        cc.radius = .4f;
        cc.center = Vector3.up;
        cc.stepOffset = 0;
        cc.slopeLimit = 45;
        cc.skinWidth = .04f;
        cc.minMoveDistance = 0;
        var pose = root.AddComponent<PredictedTransform>();
        var motor = root.AddComponent<CapsuleMotor>();
        motor.extrapolateInput = false;
        root.AddComponent<CapsulePawnView>();
        var visual = new GameObject("Graphics");
        visual.name = "Graphics";
        visual.transform.SetParent(root.transform, false);
        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Body";
        body.transform.SetParent(visual.transform, false);
        body.transform.localPosition = Vector3.up;
        body.transform.localScale = new Vector3(.8f, 1, .8f);
        UnityEngine.Object.DestroyImmediate(body.GetComponent<Collider>());
        body.GetComponent<Renderer>().sharedMaterial = playerMat;
        var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
        nose.name = "Facing";
        nose.transform.SetParent(body.transform, false);
        nose.transform.localPosition = new Vector3(0, .1f, .48f);
        nose.transform.localScale = new Vector3(.18f, .18f, .25f);
        UnityEngine.Object.DestroyImmediate(nose.GetComponent<Collider>());
        nose.GetComponent<Renderer>().sharedMaterial = marking;
        SetObject(pose, "_graphics", visual.transform);
        SetBool(pose, "_characterControllerPatch", true);
        // Configure policy on all identities in the prefab, rather than only the motor.
        foreach (var identity in root.GetComponents<PredictedIdentity>())
            identity.SetPredictionPolicyOverride(PredictionPolicy.PredictedIfOwned);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, "Assets/Game/Prefabs/PlayerCapsule.prefab");
        UnityEngine.Object.DestroyImmediate(root);

        var predicted = ScriptableObject.CreateInstance<PredictedPrefabs>();
        predicted.autoGenerate = false;
        predicted.prefabs.Add(new PredictedPrefab { prefab = prefab, pooled = false,
            guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(prefab)) });
        AssetDatabase.CreateAsset(predicted, "Assets/Game/Config/PredictedPrefabs.asset");
        var networkPrefabs = ScriptableObject.CreateInstance<NetworkPrefabs>();
        networkPrefabs.autoGenerate = false;
        AssetDatabase.CreateAsset(networkPrefabs, "Assets/Game/Config/NetworkPrefabs.asset");
        var strictPath = "Packages/dev.purrnet.purrnet/Defaults/NetworkRules/ServerStrict.asset";
        AssetDatabase.CopyAsset(strictPath, "Assets/Game/Config/ServerStrict.asset");
        var strict = AssetDatabase.LoadAssetAtPath<NetworkRules>("Assets/Game/Config/ServerStrict.asset");
        if (!strict) throw new InvalidOperationException("ServerStrict rules missing.");

        var net = new GameObject("Network");
        var transport = net.AddComponent<UDPTransport>();
        transport.address = "127.0.0.1";
        transport.serverPort = 5000;
        transport.maxConnections = ControllerContract.MaxPlayers;
        var nm = net.AddComponent<NetworkManager>();
        nm.transport = transport;
        nm.tickRate = ControllerContract.TickRate;
        nm.startServerFlags = StartFlags.Editor | StartFlags.ServerBuild;
        nm.startClientFlags = StartFlags.Editor | StartFlags.Clone | StartFlags.ClientBuild;
        SetObject(nm, "_networkRules", strict);
        SetObject(nm, "_networkPrefabs", networkPrefabs);
        SetObject(nm, "_authenticator", net.AddComponent<LocalLabAuthenticator>());
        SetInt(strict, "_defaultMiscRules.versionMismatchBehaviour", (int)VersionMismatchBehaviour.Deny);
        net.AddComponent<LabSessionBootstrap>();
        SetBool(nm, "_stopPlayingOnDisconnect", false);

        var world = new GameObject("Prediction World");
        var pm = world.AddComponent<PredictionManager>();
        SetInt(pm, "_builtInSystems", (int)(BuiltInSystems.Physics3D | BuiltInSystems.Hierarchy | BuiltInSystems.Players | BuiltInSystems.Time));
        SetInt(pm, "_physicsProvider", (int)PredictionPhysicsProvider.UnityPhysics3D);
        SetInt(pm, "_updateViewMode", (int)UpdateViewMode.LateUpdate);
        SetBool(pm, "_forwardViewOffsets", false);
        SetBool(pm, "_extrapolateMissingInputs", false);
        pm.predictedPrefabs = predicted;
        var spawner = world.AddComponent<PredictedPlayerSpawner>();
        spawner.playerPrefab = prefab;
        SetBool(spawner, "_destroyOnDisconnect", true);
        var spawnerData = new SerializedObject(spawner);
        var points = spawnerData.FindProperty("spawnPoints");
        points.arraySize = 1;
        var point = new GameObject("LabSpawn");
        point.transform.SetParent(world.transform);
        point.transform.position = ControllerContract.SharedSpawn;
        points.GetArrayElementAtIndex(0).objectReferenceValue = point.transform;
        spawnerData.ApplyModifiedPropertiesWithoutUndo();
        var overlay = net.AddComponent<SessionOverlay>();
        overlay.network = nm;
        overlay.prediction = pm;

        Box("Ground", new Vector3(0, -.25f, 0), new Vector3(40, .5f, 40), floorMat);
        floorMat.shader = Shader.Find("CapsuleGame/AntialiasedWorldGrid");
        Ramp("25 degree ramp", -7, 3, 25, rampMat);
        Ramp("40 degree ramp", 0, 5, 40, rampMat);
        Ramp("60 degree steep slope", 7, 8, 60, wallMat);
        Ramp("Ramp-backed stairs", 7, 0, 30, rampMat);
        // Visual treads only. The underlying single ramp is the only stair collision.
        for (int i = 0; i < 10; i++)
        {
            float height = (i + 1) * .3f;
            Box("Visual stair " + i, new Vector3(7, height * .5f, -2.35f + i * .52f),
                new Vector3(2.8f, height, .52f), wallMat, false);
        }
        Box("Thin dash wall", new Vector3(-4, 1, -1), new Vector3(4, 2, .2f), wallMat);
        Box("Ceiling jump test", new Vector3(-12, 2.7f, -5), new Vector3(4, .3f, 3), wallMat);
        Label("SLOPES / JUMP / DASH", new Vector3(0, .02f, -12), 1.1f);
        Label("25°", new Vector3(-7, .02f, -.7f), .7f);
        Label("40°", new Vector3(0, .02f, 1), .7f);
        Label("STAIRS = RAMP", new Vector3(7, .02f, -4), .55f);

        var camera = new GameObject("Main Camera").AddComponent<Camera>();
        camera.tag = "MainCamera";
        camera.orthographic = true;
        camera.orthographicSize = 11;
        camera.nearClipPlane = .1f;
        camera.farClipPlane = 120;
        camera.backgroundColor = new Color(.07f, .1f, .15f);
        camera.transform.SetPositionAndRotation(new Vector3(0, 16, -16), Quaternion.Euler(55.5f, 0, 0));
        camera.gameObject.AddComponent<AudioListener>();
        camera.gameObject.AddComponent<CapsuleGame.IsometricCamera>().Preview(new Vector3(0, .8f, -6));
        var light = new GameObject("Sun").AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.5f;
        light.shadows = LightShadows.Soft;
        light.transform.rotation = Quaternion.Euler(50, -30, 0);
        RenderSettings.ambientLight = new Color(.55f, .6f, .68f);
        EditorSceneManager.SaveScene(scene, ScenePath);
        PlayerSettings.bundleVersion = ControllerContract.Release;
        var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
        foreach (var entry in EditorBuildSettings.scenes) if (entry.path != ScenePath) scenes.Add(entry);
        EditorBuildSettings.scenes = scenes.ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log("Controller Lab created with ServerStrict rules and 60 Hz prediction.");
    }

    public static void FixGraphicsOrigin()
    {
        const string path = "Assets/Game/Prefabs/PlayerCapsule.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var old = root.transform.Find("Graphics");
            if (old && old.GetComponent<Renderer>())
            {
                old.name = "Body";
                var graphics = new GameObject("Graphics").transform;
                graphics.SetParent(root.transform, false);
                old.SetParent(graphics, false);
                old.localPosition = Vector3.up;
                SetObject(root.GetComponent<PredictedTransform>(), "_graphics", graphics);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static Material Material(string name, Color color)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, color = color };
        AssetDatabase.CreateAsset(m, "Assets/Game/Materials/" + name + ".mat");
        return m;
    }
    static GameObject Box(string name, Vector3 pos, Vector3 size, Material mat, bool collision = true)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.position = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collision) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }
    static void Ramp(string name, float x, float z, float angle, Material mat)
    {
        var ramp = Box(name, Vector3.zero, Vector3.one, mat);
        LabPresentationUpgrade.ConfigureRamp(ramp, x, z, angle, mat);
    }
    static void Label(string text, Vector3 position, float scale)
    {
        var go = new GameObject(text);
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(90, 0, 0));
        var mesh = go.AddComponent<TextMesh>();
        mesh.text = text;
        mesh.anchor = TextAnchor.MiddleCenter;
        mesh.characterSize = .3f * scale;
        mesh.fontSize = 48;
        mesh.color = new Color(.7f, .8f, .85f);
    }
    static void SetObject(UnityEngine.Object target, string field, UnityEngine.Object value)
    {
        var s = new SerializedObject(target);
        s.FindProperty(field).objectReferenceValue = value;
        s.ApplyModifiedPropertiesWithoutUndo();
    }
    static void SetBool(UnityEngine.Object target, string field, bool value)
    {
        var s = new SerializedObject(target);
        s.FindProperty(field).boolValue = value;
        s.ApplyModifiedPropertiesWithoutUndo();
    }
    static void SetInt(UnityEngine.Object target, string field, int value)
    {
        var s = new SerializedObject(target);
        s.FindProperty(field).intValue = value;
        s.ApplyModifiedPropertiesWithoutUndo();
    }
}
