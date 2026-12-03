using System.IO;
using Unity.Multiplayer.PlayMode;
using UnityEngine;

// Where the project lives and whether this editor instance may write authoring assets.
// Multiplayer Play Mode virtual players share the project folder, so only the main editor
// authors assets; the others only play.
public static class ProjectLocation
{
    public static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

    public static bool IsMainEditor => CurrentPlayer.IsMainEditor;
}
