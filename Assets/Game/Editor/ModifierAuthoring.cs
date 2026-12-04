using System;
using CapsuleGame;
using UnityEditor;
using UnityEngine.SceneManagement;

public static class ModifierAuthoring
{
    public static string Apply()
    {
        if(EditorApplication.isPlaying||!ProjectLocation.IsMainEditor||SceneManager.GetActiveScene().path!=ControllerSceneBuilder.ScenePath||SceneManager
            .GetActiveScene().isDirty)
            throw new InvalidOperationException("Use the saved original lab in Edit Mode.");
        PlayerSettings.bundleVersion=ControllerContract.Release;
        AssetDatabase.SaveAssets();
        ControllerContractValidator.ValidateLab();
        CombatContractValidator.ValidateLab();
        return "Modifier schema authored; six skill definitions preserved; "+ControllerContract.Release;
    }
}
