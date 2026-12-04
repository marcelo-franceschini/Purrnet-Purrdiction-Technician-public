using System;
using CapsuleGame;
using CapsuleGame.Combat;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class PassiveShieldAuthoring
{
    public static string Apply()
    {
        if(EditorApplication.isPlaying||!ProjectLocation.IsMainEditor||SceneManager.GetActiveScene().path!=ControllerSceneBuilder.ScenePath||SceneManager
            .GetActiveScene().isDirty)
            throw new InvalidOperationException("Use the saved original lab in Edit Mode.");
        var catalogue=AssetDatabase.LoadAssetAtPath<AbilityCatalogue>(CombatLabAuthoring.CataloguePath);
        if(!catalogue||catalogue.definitions==null)throw new InvalidOperationException("Existing catalogue missing.");
        // Keep the authored six attacks byte-for-byte; only remove the retired slot.
        if(catalogue.definitions.Length==7)Array.Resize(ref catalogue.definitions,6);
        catalogue.Validate();
        EditorUtility.SetDirty(catalogue);
        CombatContract.Install(catalogue);
        PlayerSettings.bundleVersion=ControllerContract.Release;
        AssetDatabase.SaveAssets();
        ControllerContractValidator.ValidateLab();
        CombatContractValidator.ValidateLab();
        return "Six authored attacks retained; passive player shield30; version "+ControllerContract.Release;
    }
}
