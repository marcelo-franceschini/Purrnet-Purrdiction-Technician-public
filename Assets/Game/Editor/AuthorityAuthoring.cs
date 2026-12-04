using System;
using CapsuleGame;
using PurrNet;
using PurrNet.Transports;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class AuthorityAuthoring
{
    public static string Apply()
    {
        var scene=SceneManager.GetActiveScene();
        if(EditorApplication.isPlaying||!ProjectLocation.IsMainEditor||scene.path!=ControllerSceneBuilder.ScenePath||scene.isDirty)
            throw new InvalidOperationException("Saved original lab in Edit Mode required");
        var network=UnityEngine.Object.FindAnyObjectByType<NetworkManager>();
        network.GetComponent<UDPTransport>().maxConnections=ControllerContract.MaxPlayers;
        EditorUtility.SetDirty(network.GetComponent<UDPTransport>());
        PlayerSettings.bundleVersion=ControllerContract.Release;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        ControllerContractValidator.ValidateLab();
        CombatContractValidator.ValidateLab();
        return "Authored30-player transport capacity; bounded combat64/256/128; "+ControllerContract.Fingerprint;
    }
}
