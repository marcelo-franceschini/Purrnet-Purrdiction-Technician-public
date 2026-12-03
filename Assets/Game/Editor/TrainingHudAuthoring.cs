using System;
using CapsuleGame;
using PurrNet.Prediction;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

public static class TrainingHudAuthoring
{
    public const string Folder="Assets/Game/UI";
    [MenuItem("Game/Upgrade Training HUD")]
    public static void Apply()
    {
        var scene=SceneManager.GetActiveScene();
        if(EditorApplication.isPlaying||scene.path!=ControllerSceneBuilder.ScenePath||SceneManager.sceneCount!=1||scene.isDirty||!ProjectLocation.IsMainEditor)
            throw new InvalidOperationException("Use only the saved original ControllerLab in Edit Mode.");
        var layout=AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Folder+"/TrainingHud.uxml");
        var style=AssetDatabase.LoadAssetAtPath<StyleSheet>(Folder+"/TrainingHud.uss");
        var theme=AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(Folder+"/TrainingHud.tss");
        if(!layout||!style||!theme)throw new InvalidOperationException("Import the HUD layout/style/theme first.");
        var settings=AssetDatabase.LoadAssetAtPath<PanelSettings>(Folder+"/TrainingPanel.asset");
        if(!settings)
        {
            settings=ScriptableObject.CreateInstance<PanelSettings>();
            AssetDatabase.CreateAsset(settings,Folder+"/TrainingPanel.asset");
        }
        settings.scaleMode=PanelScaleMode.ConstantPixelSize;
        settings.scale=1;
        settings.sortingOrder=100;
        settings.themeStyleSheet=theme;
        EditorUtility.SetDirty(settings);
        var overlay=UnityEngine.Object.FindAnyObjectByType<SessionOverlay>();
        overlay.layout=layout;
        overlay.stylesheet=style;
        overlay.panelSettings=settings;
        EditorUtility.SetDirty(overlay);
        var spawner=UnityEngine.Object.FindAnyObjectByType<PredictedPlayerSpawner>();
        var data=new SerializedObject(spawner);
        var points=data.FindProperty("spawnPoints");
        var first=points.arraySize>0?points.GetArrayElementAtIndex(0).objectReferenceValue as Transform:null;
        if(!first)throw new InvalidOperationException("Existing clear spawn point missing.");
        var obsolete=new System.Collections.Generic.List<GameObject>();
        for(int i=1;i<points.arraySize;i++)
        {
            var t=points.GetArrayElementAtIndex(i).objectReferenceValue as Transform;
            if(t&&t!=first)obsolete.Add(t.gameObject);
        }
        first.name="LabSpawn";
        first.SetPositionAndRotation(ControllerContract.SharedSpawn,Quaternion.identity);
        points.arraySize=1;
        points.GetArrayElementAtIndex(0).objectReferenceValue=first;
        data.ApplyModifiedPropertiesWithoutUndo();
        foreach(var old in obsolete)UnityEngine.Object.DestroyImmediate(old);
        PlayerSettings.bundleVersion=ControllerContract.Release;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        ControllerContractValidator.ValidateLab();
        Validate();
    }
    public static void Validate()
    {
        var overlays=UnityEngine.Object.FindObjectsByType<SessionOverlay>();
        if(overlays.Length!=1||!overlays[0].layout||!overlays[0].stylesheet||!overlays[0].panelSettings||!overlays[0].panelSettings.themeStyleSheet)
            throw new InvalidOperationException("One configured local HUD bootstrap is required.");
        if(overlays[0].panelSettings.scaleMode!=PanelScaleMode.ConstantPixelSize||overlays[0].panelSettings.scale!=1)
            throw new InvalidOperationException("Authored panel sizing must be fixed; runtime uses its own settings copy.");
        if(UnityEngine.Object.FindObjectsByType<UIDocument>().Length!=0)
            throw new InvalidOperationException("HUD documents are client presentation instances, not saved scene objects.");
    }
}
