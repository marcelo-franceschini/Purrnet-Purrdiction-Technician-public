using CapsuleGame;
using UnityEditor;
using UnityEngine;

public static class KernelProfile
{
    public static string Run()
    {
        if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Profile the kernel in Edit Mode.");
        var go = new GameObject("Temporary kernel profile");
        try
        {
            go.layer = 8;
            go.transform.position = new Vector3(-15, .04f, -12);
            var cc = go.AddComponent<CharacterController>();
            cc.center = Vector3.up;
            cc.height = 2;
            cc.radius = .4f;
            cc.skinWidth = .04f;
            cc.stepOffset = 0;
            cc.minMoveDistance = 0;
            Physics.SyncTransforms();
            var state = new CapsuleMotor.MoveState { spawn = go.transform.position, facing = Vector3.forward };
            for (int i = 0; i < 200; i++) CapsuleSimulation.Step(cc, default, ref state, 1f / 60, 1);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 10000; i++) CapsuleSimulation.Step(cc, default, ref state, 1f / 60, 1);
            long allocated = System.GC.GetAllocatedBytesForCurrentThread() - before;
            clock.Stop();
            string report = $"Editor Mono idle kernel only: 10000 ticks, {clock.Elapsed.TotalMilliseconds:F2} ms total, {clock.Elapsed.TotalMilliseconds / 10:F2} us/tick, {allocated} managed bytes on current thread. Excludes rendering, transport, packing/history and replay overhead.";
            System.IO.Directory.CreateDirectory("TestResults");
            System.IO.File.WriteAllText("TestResults/kernel-profile.txt", report);
            return report;
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }
}
