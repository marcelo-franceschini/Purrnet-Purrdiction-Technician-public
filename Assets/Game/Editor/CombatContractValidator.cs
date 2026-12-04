using System;
using CapsuleGame.Combat;
using PurrNet;
using PurrNet.Prediction;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public sealed class CombatContractValidator : IPreprocessBuildWithReport
{
    public int callbackOrder=>1;
    public void OnPreprocessBuild(BuildReport report)=>ValidateLab();
    public static void ValidateLab()
    {
        TrainingHudAuthoring.Validate();
        var worlds=UnityEngine.Object.FindObjectsByType<CombatWorld>();
        if(worlds.Length!=1)throw new InvalidOperationException("One combat world is required.");
        var world=worlds[0];
        CombatContract.Install(world.catalogue);
        if(CombatContract.HurtLayer!=CombatContract.HurtboxLayer||!world.projectilePrefab||!world
            .areaPrefab)throw new InvalidOperationException("Combat requires layer 9 and both transient prefabs.");
        if(!Physics.GetIgnoreLayerCollision(8,9)||!Physics.GetIgnoreLayerCollision(9,9)
            )throw new InvalidOperationException("Locomotion and hurtbox layer collision settings differ from the contract.");
        if(world.GetResolvedPredictionPolicy()!=PredictionPolicy
            .FullPrediction)throw new InvalidOperationException("Combat coordinator must fully participate in prediction.");
        var manager=world.GetComponent<PredictionManager>();
        var managerData=new SerializedObject(manager);
        if(managerData.FindProperty("_forwardViewOffsets").boolValue!=CombatContract.ForwardViewOffsets||
            managerData.FindProperty("_maxLagCompensationSeconds").floatValue!=CombatContract.MaxRewindSeconds)
            throw new InvalidOperationException("Combat requires forwarded view offsets and the explicit 0.15-second server rewind cap.");
        foreach(var path in new[]{ControllerContractValidator.PrefabPath,CombatLabAuthoring.DummyPath})
        {
            var root=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            ValidateActor(root);
        }
        foreach(var prefab in new[]{world.projectilePrefab,world.areaPrefab})
        {
            int registered=0;
            foreach(var entry in manager.predictedPrefabs.prefabs)if(entry.prefab==prefab)
            {
                if(entry.pooled)throw new InvalidOperationException("Combat transients are not qualified for pooling.");
                registered++;
            }
            if(registered!=1||!prefab.GetComponent<PredictedTransform>()||prefab.GetComponentInChildren<Rigidbody>(true)||prefab
                .GetComponentInChildren<Collider>(true))throw new InvalidOperationException("Transient prefab must be registered once, non-pooled and " +
                "cast-only.");
            if(prefab.transform.localScale!=Vector3.one)throw new InvalidOperationException("Transient root scale must be one.");
            foreach(var identity in prefab.GetComponents<PredictedIdentity>())
                if(identity.GetResolvedPredictionPolicy()!=PredictionPolicy
                    .PredictedIfOwned)throw new InvalidOperationException("Transient ownership prediction policy is invalid.");
            if(prefab==world.projectilePrefab&&(!prefab.GetComponent<CombatProjectile>()||prefab.GetComponent<CombatArea>())||
                prefab==world.areaPrefab&&(!prefab.GetComponent<CombatArea>()||prefab
                    .GetComponent<CombatProjectile>()))throw new InvalidOperationException("Transient prefab has the wrong combat simulation component.");
        }
        var actors=UnityEngine.Object.FindObjectsByType<CombatActor>();
        if(actors.Length+CapsuleGame.ControllerContract.MaxPlayers>CombatContract
            .MaxActors)throw new InvalidOperationException("Authored targets plus all admitted players exceed the combat actor limit.");
        foreach(var a in actors)ValidateActor(a.gameObject);
        var dummy=AssetDatabase.LoadAssetAtPath<GameObject>(CombatLabAuthoring.DummyPath);
        int dummyEntries=0;
        foreach(var entry in manager.predictedPrefabs.prefabs)if(entry.prefab==dummy)
        {
            dummyEntries++;
            if(entry.pooled)throw new InvalidOperationException("Target pooling is not qualified.");
        }
        if(dummyEntries!=1)throw new InvalidOperationException("Target must be registered exactly once.");
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
        if(!world.diagnosticShader)throw new InvalidOperationException("Combat diagnostic shader reference missing.");
#endif
    }
    public static void ValidateActor(GameObject root)
    {
        if(!root||!root.GetComponent<CombatActor>()||!root.GetComponent<ColliderRollback>()
            )throw new InvalidOperationException("Combat actor/history missing.");
        if(root.transform.lossyScale!=Vector3.one||root.layer!=LayerMask.NameToLayer("Player")
            )throw new InvalidOperationException("Combat actor root must have unit scale and Player layer.");
        CapsuleGame.ControllerContract.ValidateCapsule(root.GetComponent<CharacterController>(),CapsuleGame.ControllerContract.WorldMask);
        var pose=root.GetComponent<PredictedTransform>();
        if(!pose||!new SerializedObject(pose).FindProperty("_characterControllerPatch")
            .boolValue)throw new InvalidOperationException("Combat actor pose requires the character-controller patch.");
        var expected=root.GetComponent<CombatDummy>()?PredictionPolicy.ServerRelay:PredictionPolicy.PredictedIfOwned;
        foreach(var identity in root.GetComponents<PredictedIdentity>()
            )if(identity
            .GetResolvedPredictionPolicy()!=expected)throw new InvalidOperationException("Actor simulation and pose policies must match the ownership/target " +
            "contract.");
        var hurt=root.GetComponentInChildren<Hurtbox>(true);
        var c=hurt?hurt.GetComponent<CapsuleCollider>():null;
        if(!hurt||!c||hurt.transform.parent!=root.transform||hurt.transform.localPosition.sqrMagnitude>0||hurt.transform.localRotation!=Quaternion.identity||
            hurt.transform.localScale!=Vector3.one||
            c.height!=CombatContract.HurtHeight||c.radius!=CombatContract.HurtRadius||c.center!=Vector3.up||c.direction!=1||!c.isTrigger||hurt.gameObject
                .layer!=CombatContract.HurtLayer)
            throw new InvalidOperationException("Fixed combat hurtbox geometry/layer is invalid.");
        var graphics=root.transform.Find("Graphics");
        if(!graphics||hurt.transform.IsChildOf(graphics))throw new InvalidOperationException("Hurtbox must be outside smoothed graphics.");
        if(root.GetComponentsInChildren<Hurtbox>(true).Length!=1||root.GetComponentsInChildren<Collider>(true).Length!=2||graphics
            .GetComponentsInChildren<Collider>(true).Length!=0)
            throw new InvalidOperationException("Actor must contain exactly its locomotion capsule and one fixed hurtbox; graphics have no colliders.");
        var history=root.GetComponent<ColliderRollback>();
        var serialized=new SerializedObject(history);
        if(serialized.FindProperty("_autoAddAllChildren").boolValue||history.storeHistoryInSeconds!=CombatContract.HistorySeconds||history.colliders3D==null||
            history.colliders3D.Length!=1||history.colliders3D[0]!=c)
            throw new InvalidOperationException("History must record only the fixed hurtbox for 0.5 seconds.");
    }
}
