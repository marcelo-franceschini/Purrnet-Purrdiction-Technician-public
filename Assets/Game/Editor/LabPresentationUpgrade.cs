using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using CapsuleGame;

// Scene changes are authored through Unity; collision has no stair/step workaround.
public static class LabPresentationUpgrade
{
    [MenuItem("Game/Repair Lab Surfaces And Camera")]
    public static void Apply()
    {
        if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Stop Play Mode before authoring surfaces.");
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != ControllerSceneBuilder.ScenePath || EditorSceneManager.sceneCount != 1 ||
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
            throw new System.InvalidOperationException("This migration only supports the single ControllerLab scene.");
        var entries = new[] {
            ("25 degree ramp", -7f, 3f, 25f), ("40 degree ramp", 0f, 5f, 40f),
            ("60 degree steep slope", 7f, 8f, 60f), ("Ramp-backed stairs", 7f, 0f, 30f) };
        foreach (var entry in entries)
            if (!GameObject.Find(entry.Item1) || !GameObject.Find(entry.Item1).GetComponent<Renderer>())
                throw new System.InvalidOperationException("Missing lab fixture: " + entry.Item1);
        if (!GameCamera.Main || !AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/Floor.mat"))
            throw new System.InvalidOperationException("Lab camera/floor material missing.");
        foreach (var entry in entries)
        {
            var ramp = GameObject.Find(entry.Item1);
            if (!ramp) continue;
            var material = ramp.GetComponent<Renderer>().sharedMaterial;
            ConfigureRamp(ramp, entry.Item2, entry.Item3, entry.Item4, material);
            var oldLanding = GameObject.Find(entry.Item1 + " landing");
            if (oldLanding) Object.DestroyImmediate(oldLanding);
        }
        foreach (var go in Object.FindObjectsByType<GameObject>())
            if (go.name == "Grid X" || go.name == "Grid Z") Object.DestroyImmediate(go);
        var floor = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/Floor.mat");
        floor.shader = Shader.Find("CapsuleGame/AntialiasedWorldGrid");
        EditorUtility.SetDirty(floor);
        var camera = GameCamera.Main;
        var rig = camera.GetComponent<CapsuleGame.IsometricCamera>();
        if (!rig) rig = camera.gameObject.AddComponent<CapsuleGame.IsometricCamera>();
        rig.Preview(new Vector3(0, .8f, -6));
        EditorUtility.SetDirty(camera);
        EditorUtility.SetDirty(rig);
        EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
    }

    public static void ConfigureRamp(GameObject go, float x, float z, float angle, Material material)
    {
        const string folder = "Assets/Game/Geometry";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Game", "Geometry");
        var path = folder + "/Ramp" + angle.ToString("F0") + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool exists = mesh;
        if (!exists) mesh = new Mesh { name = "Continuous Ramp " + angle };
        else mesh.Clear();
        float a = angle * Mathf.Deg2Rad;
        float height = 6 * Mathf.Sin(a);
        float start = -3 * Mathf.Cos(a) - .15f * Mathf.Sin(a);
        float crest = 3 * Mathf.Cos(a) - .15f * Mathf.Sin(a);
        float end = crest + 3;
        // Extrude this closed cross-section: base, outer end, landing, crest, foot.
        var section = new[] { new Vector2(start, -.2f), new Vector2(end, -.2f),
            new Vector2(end, height), new Vector2(crest, height), new Vector2(start, 0) };
        var vertices = new Vector3[10];
        for (int i = 0; i < 5; i++)
        {
            vertices[i] = new Vector3(-1.5f, section[i].y, section[i].x);
            vertices[i + 5] = new Vector3(1.5f, section[i].y, section[i].x);
        }
        var triangles = new System.Collections.Generic.List<int>(48);
        for (int i = 1; i < 4; i++)
        {
            triangles.AddRange(new[] { 0, i, i + 1, 5, i + 6, i + 5 });
        }
        for (int i = 0; i < 5; i++)
        {
            int next = (i + 1) % 5;
            triangles.AddRange(new[] { i, next + 5, next, i, i + 5, next + 5 });
        }
        mesh.vertices = vertices;
        mesh.triangles = triangles.ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        if (!exists) AssetDatabase.CreateAsset(mesh, path);
        else EditorUtility.SetDirty(mesh);
        go.transform.SetPositionAndRotation(new Vector3(x, 0, z), Quaternion.identity);
        go.transform.localScale = Vector3.one;
        var box = go.GetComponent<BoxCollider>();
        if (box) Object.DestroyImmediate(box);
        var collider = go.GetComponent<MeshCollider>();
        if (!collider) collider = go.AddComponent<MeshCollider>();
        collider.sharedMesh = null;
        collider.sharedMesh = mesh;
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<Renderer>().sharedMaterial = material;
    }
}
