using System;
using CapsuleGame;
using CapsuleGame.Combat;
using PurrNet;
using PurrNet.Prediction;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CombatLabAuthoring
{
    public const string CataloguePath="Assets/Game/Config/Combat/RawAbilities.asset";
    public const string ProjectilePath="Assets/Game/Prefabs/Combat/Bolt.prefab",AreaPath="Assets/Game/Prefabs/Combat/GroundBox.prefab",
        DummyPath="Assets/Game/Prefabs/Combat/Target.prefab";
    [MenuItem("Game/Upgrade Raw Combat Lab")]
    public static void Apply()
    {
        var scene=SceneManager.GetActiveScene();
        if(EditorApplication.isPlaying||scene.path!=ControllerSceneBuilder.ScenePath||SceneManager.sceneCount!=1||scene.isDirty)
            throw new InvalidOperationException("Open only the saved ControllerLab in Edit Mode.");
        if(!ProjectLocation.IsMainEditor)throw new InvalidOperationException("Author combat assets in the main editor, not in a virtual player.");
        Folder("Assets/Game/Config/Combat");
        Folder("Assets/Game/Prefabs/Combat");
        ConfigureLayers();
        var catalogue=AssetDatabase.LoadAssetAtPath<AbilityCatalogue>(CataloguePath);
        if(!catalogue)
        {
            catalogue=ScriptableObject.CreateInstance<AbilityCatalogue>();
            catalogue.definitions=CombatContract.Defaults();
            AssetDatabase.CreateAsset(catalogue,CataloguePath);
        }
        catalogue.Validate();
        CombatContract.Install(catalogue);
        var player=PrefabUtility.LoadPrefabContents(ControllerContractValidator.PrefabPath);
        UnityEngine.Object interpolation;
        try
        {
            var pose=player.GetComponent<PredictedTransform>();
            interpolation=new SerializedObject(pose).FindProperty("_interpolationSettings").objectReferenceValue;
            ConfigureActor(player);
            PrefabUtility.SaveAsPrefabAsset(player,ControllerContractValidator.PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(player);
        }
        var shot=Transient(ProjectilePath,false,interpolation);
        var area=Transient(AreaPath,true,interpolation);
        var dummy=Dummy(interpolation);
        var manager=UnityEngine.Object.FindAnyObjectByType<PredictionManager>();
        var managerData=new SerializedObject(manager);
        managerData.FindProperty("_forwardViewOffsets").boolValue=CombatContract.ForwardViewOffsets;
        managerData.FindProperty("_maxLagCompensationSeconds").floatValue=CombatContract.MaxRewindSeconds;
        managerData.ApplyModifiedPropertiesWithoutUndo();
        var world=manager.GetComponent<CombatWorld>();
        if(!world)world=manager.gameObject.AddComponent<CombatWorld>();
        world.catalogue=catalogue;
        world.projectilePrefab=shot;
        world.areaPrefab=area;
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
        world.diagnosticShader=Shader.Find("CapsuleGame/CombatDebugLines");
#endif
        world.SetPredictionPolicyOverride(PredictionPolicy.FullPrediction);
        EditorUtility.SetDirty(world);
        Register(manager.predictedPrefabs,shot);
        Register(manager.predictedPrefabs,area);
        Register(manager.predictedPrefabs,dummy);
        var fixtures=GameObject.Find("Raw Combat Fixtures");
        if(!fixtures)
        {
            fixtures=new GameObject("Raw Combat Fixtures");
            Vector3[] points={new Vector3(12,.04f,-8),new Vector3(15,.04f,-4),new Vector3(13,.04f,2),new Vector3(-15,.04f,9)};
            for(int i=0;i<points.Length;i++)
            {
                var target=(GameObject)PrefabUtility.InstantiatePrefab(dummy,scene);
                target.name=i==2?"Moving Combat Target":"Combat Target "+(i+1);
                target.transform.SetParent(fixtures.transform);
                target.transform.position=points[i];
                if(i==2)
                {
                    var data=new SerializedObject(target.GetComponent<CombatDummy>());
                    data.FindProperty("moving").boolValue=true;
                    data.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }
        foreach(var entry in new[]{("Near Target A",new Vector3(-7,.04f,-10)),("Near Target B",new Vector3(1,.04f,-10))})
            if(!GameObject.Find(entry.Item1))
            {
                var target=(GameObject)PrefabUtility.InstantiatePrefab(dummy,scene);
                target.name=entry.Item1;
                target.transform.SetParent(fixtures.transform);
                target.transform.position=entry.Item2;
            }
        PlayerSettings.bundleVersion=ControllerContract.Release;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        ControllerContractValidator.ValidateLab();
        CombatContractValidator.ValidateLab();
    }
    static void Folder(string path)
    {
        int slash=path.LastIndexOf('/');
        string parent=path.Substring(0,slash);
        if(!AssetDatabase.IsValidFolder(parent))Folder(parent);
        if(!AssetDatabase.IsValidFolder(path))AssetDatabase.CreateFolder(parent,path.Substring(slash+1));
    }
    static void ConfigureLayers()
    {
        var tags=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layer=tags.FindProperty("layers").GetArrayElementAtIndex(9);
        if(!string.IsNullOrEmpty(layer.stringValue)&&layer
            .stringValue!="Hurtbox")throw new InvalidOperationException("Layer 9 is occupied; choose an explicit free hurtbox layer.");
        layer.stringValue="Hurtbox";
        tags.ApplyModifiedPropertiesWithoutUndo();
        Physics.IgnoreLayerCollision(8,9,true);
        Physics.IgnoreLayerCollision(9,9,true);
    }
    static void ConfigureActor(GameObject root)
    {
        if(root.GetComponent<CombatDummy>())
        {
            root.layer=LayerMask.NameToLayer("Player");
            var cc=root.GetComponent<CharacterController>();
            if(!cc)cc=root.AddComponent<CharacterController>();
            cc.height=ControllerContract.Height;
            cc.radius=ControllerContract.Radius;
            cc.center=Vector3.up;
            cc.skinWidth=ControllerContract.Skin;
            cc.stepOffset=0;
            cc.minMoveDistance=0;
            cc.slopeLimit=ControllerContract.SlopeLimit;
        }
        if(!root.GetComponent<CombatActor>())root.AddComponent<CombatActor>();
        var child=root.transform.Find("Hurtbox");
        if(!child)
        {
            child=new GameObject("Hurtbox").transform;
            child.SetParent(root.transform,false);
        }
        child.gameObject.layer=CombatContract.HurtLayer;
        var capsule=child.GetComponent<CapsuleCollider>();
        if(!capsule)capsule=child.gameObject.AddComponent<CapsuleCollider>();
        capsule.center=Vector3.up;
        capsule.height=2;
        capsule.radius=.4f;
        capsule.direction=1;
        capsule.isTrigger=true;
        if(!child.GetComponent<Hurtbox>())child.gameObject.AddComponent<Hurtbox>();
        var rollback=root.GetComponent<ColliderRollback>();
        if(!rollback)rollback=root.AddComponent<ColliderRollback>();
        var data=new SerializedObject(rollback);
        data.FindProperty("_autoAddAllChildren").boolValue=false;
        data.FindProperty("_storeHistoryInSeconds").floatValue=CombatContract.HistorySeconds;
        var list=data.FindProperty("_colliders3D");
        list.arraySize=1;
        list.GetArrayElementAtIndex(0).objectReferenceValue=capsule;
        data.ApplyModifiedPropertiesWithoutUndo();
        root.GetComponent<CombatActor>().RefreshReferences();
    }
    static void Pose(GameObject root,Transform graphics,UnityEngine.Object interpolation,PredictionPolicy policy)
    {
        var pose=root.GetComponent<PredictedTransform>();
        var data=new SerializedObject(pose);
        data.FindProperty("_graphics").objectReferenceValue=graphics;
        data.FindProperty("_interpolationSettings").objectReferenceValue=interpolation;
        data.FindProperty("_characterControllerPatch").boolValue=root.GetComponent<CharacterController>();
        data.ApplyModifiedPropertiesWithoutUndo();
        foreach(var identity in root.GetComponents<PredictedIdentity>())identity.SetPredictionPolicyOverride(policy);
    }
    static GameObject Transient(string path,bool area,UnityEngine.Object interpolation)
    {
        var existing=AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if(existing)return existing;
        var root=new GameObject(area?"GroundBox":"Bolt");
        try
        {
            root.AddComponent<PredictedTransform>();
            if(area)root.AddComponent<CombatArea>();
            else root.AddComponent<CombatProjectile>();
            var graphics=new GameObject("Graphics").transform;
            graphics.SetParent(root.transform,false);
            Pose(root,graphics,interpolation,PredictionPolicy.PredictedIfOwned);
            return PrefabUtility.SaveAsPrefabAsset(root,path);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }
    static GameObject Dummy(UnityEngine.Object interpolation)
    {
        var existing=AssetDatabase.LoadAssetAtPath<GameObject>(DummyPath);
        if(existing)
        {
            var contents=PrefabUtility.LoadPrefabContents(DummyPath);
            try
            {
                ConfigureActor(contents);
                Pose(contents,contents.transform.Find("Graphics"),interpolation,PredictionPolicy.ServerRelay);
                return PrefabUtility.SaveAsPrefabAsset(contents,DummyPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }
        var root=new GameObject("CombatTarget");
        try
        {
            root.AddComponent<PredictedTransform>();
            root.AddComponent<CombatDummy>();
            ConfigureActor(root);
            var graphics=new GameObject("Graphics").transform;
            graphics.SetParent(root.transform,false);
            var body=GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.transform.SetParent(graphics,false);
            body.transform.localPosition=Vector3.up;
            body.transform.localScale=new Vector3(.8f,1,.8f);
            UnityEngine.Object.DestroyImmediate(body.GetComponent<Collider>());
            body.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/Capsule.mat");
            Pose(root,graphics,interpolation,PredictionPolicy.ServerRelay);
            return PrefabUtility.SaveAsPrefabAsset(root,DummyPath);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }
    static void Register(PredictedPrefabs registry,GameObject prefab)
    {
        foreach(var entry in registry.prefabs)if(entry.prefab==prefab)return;
        registry.prefabs.Add(new PredictedPrefab {prefab=prefab,pooled=false,guid=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(prefab))});
        EditorUtility.SetDirty(registry);
    }
}
