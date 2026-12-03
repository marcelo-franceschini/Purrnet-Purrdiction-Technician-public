using CapsuleGame;
using PurrNet;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ControllerHardeningUpgrade
{
    public static void Apply()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.path != ControllerSceneBuilder.ScenePath || EditorSceneManager.sceneCount != 1 || scene.isDirty)
            throw new System.InvalidOperationException("Open only the saved ControllerLab scene in Edit Mode.");
        const string path = "Assets/Game/Prefabs/PlayerCapsule.prefab";
        var prefab = PrefabUtility.LoadPrefabContents(path);
        try
        {
            if (!prefab.GetComponent<CapsuleInputReader>()) prefab.AddComponent<CapsuleInputReader>();
            if (!prefab.GetComponent<CapsulePawnView>()) prefab.AddComponent<CapsulePawnView>();
            prefab.GetComponent<CapsuleMotor>().extrapolateInput = false;
            PrefabUtility.SaveAsPrefabAsset(prefab, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefab);
        }
        NetworkManager network = null;
        foreach (var root in scene.GetRootGameObjects())
            if (root.TryGetComponent<NetworkManager>(out var found)) network = found;
        if (!network) throw new System.InvalidOperationException("ControllerLab NetworkManager missing.");
        if (!network.TryGetComponent<LocalLabAuthenticator>(out var auth)) auth = Undo.AddComponent<LocalLabAuthenticator>(network.gameObject);
        var data = new SerializedObject(network);
        data.FindProperty("_authenticator").objectReferenceValue = auth;
        data.ApplyModifiedProperties();
        if (!network.GetComponent<LabSessionBootstrap>()) Undo.AddComponent<LabSessionBootstrap>(network.gameObject);
        var rules = new SerializedObject(network.networkRules);
        rules.FindProperty("_defaultMiscRules.versionMismatchBehaviour").intValue = (int)VersionMismatchBehaviour.Deny;
        rules.ApplyModifiedProperties();
        var world = UnityEngine.Object.FindAnyObjectByType<PurrNet.Prediction.PredictionManager>();
        var prediction = new SerializedObject(world);
        prediction.FindProperty("_extrapolateMissingInputs").boolValue = false;
        prediction.ApplyModifiedProperties();
        PlayerSettings.bundleVersion = ControllerContract.Release;
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        ControllerContractValidator.ValidateLab();
    }
}
