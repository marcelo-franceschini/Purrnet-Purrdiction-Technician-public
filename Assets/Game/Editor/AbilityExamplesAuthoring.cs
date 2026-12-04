using System;
using CapsuleGame.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class AbilityExamplesAuthoring
{
    public const string CataloguePath = "Assets/Game/Config/Combat/AbilityExamples.asset";

    [MenuItem("Game/Prepare Ability Examples")]
    public static void Apply()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.path != ControllerSceneBuilder.ScenePath ||
            SceneManager.sceneCount != 1 || scene.isDirty || !ProjectLocation.IsMainEditor)
            throw new InvalidOperationException("Prepare examples in the saved original ControllerLab, in Edit Mode.");
        var catalogue = AbilityCatalogueAssets.Write(CataloguePath, true);
        var world = UnityEngine.Object.FindAnyObjectByType<CombatWorld>();
        if (!world) throw new InvalidOperationException("CombatWorld missing.");
        world.catalogue = catalogue;
        world.abilityShader = Shader.Find("CapsuleGame/AbilityPreview");
        EditorUtility.SetDirty(world);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        CombatContractValidator.ValidateLab();
    }
}
