using System;
using System.IO;
using CapsuleGame;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// Feeds the real input device in the Editor only; normal owner input is uploaded to the server.
public static class NetworkInputProbe
{
    static double _start;
    static Vector3 _position;
    static Vector3 _expectedDirection;
    static bool _released;
    static bool _crestProbe;
    static bool _crestArrived;
    static NetworkProbeScope _scope;
    static bool _armed;
    static string _last = "Not run";
    public static string Result => _last;
    public static void Begin()
        => BeginInternal(false);
    static void BeginInternal(bool crest)
    {
        if (!EditorApplication.isPlaying || !CapsuleMotor.Local) throw new InvalidOperationException("Start a connected player first.");
        _scope = new NetworkProbeScope(crest ? "crest40" : "camera-right");
        _armed = false;
        _start = EditorApplication.timeSinceStartup;
        _position = CapsuleMotor.Local.transform.position;
        var direction = CapsuleMotor.CameraRelativeInput(Vector2.right, GameCamera.Main.transform.rotation);
        _expectedDirection = new Vector3(direction.x, 0, direction.y);
        _released = false;
        _last = "Running";
        _crestProbe = crest;
        _crestArrived = false;
        EditorApplication.update -= Feed;
        EditorApplication.update += Feed;
    }
    public static void BeginCrest()
        => BeginInternal(true);
    static void Feed()
    {
        try
        {
            FeedChecked();
        }
        catch (Exception e)
        {
            Finish("FAIL " + e.Message);
        }
    }
    static void FeedChecked()
    {
        if (!EditorApplication.isPlaying || !CapsuleMotor.Local || !NetworkProbeScope.Busy || !_scope.OwnsSamePawn)
        {
            Finish("FAIL stopped or ownership changed before completion");
            return;
        }
        if (!_armed)
        {
            if (_scope.ReadServer() == null)
            {
                if (EditorApplication.timeSinceStartup - _start > 5) Finish("FAIL no authoritative baseline");
                return;
            }
            _start = EditorApplication.timeSinceStartup;
            _armed = true;
        }
        double elapsed = EditorApplication.timeSinceStartup - _start;
        if (elapsed < .15) return;
        if (_crestProbe)
        {
            var p = CapsuleMotor.Local.transform.position;
            if (p.z >= 8.4f && p.y > 3.7f) _crestArrived = true;
            if (_crestArrived)
            {
                InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
                // Reconciliation compares stopped poses. A moving owner predicts ahead of the server.
                if (p.z > 8 && p.y > 3.7f && CapsuleMotor.Local.Snapshot.grounded &&
                    _scope.ServerAgrees(CapsuleMotor.Local.Snapshot.jumpActivations, CapsuleMotor.Local.Snapshot.dashActivations))
                    Finish($"PASS real owner input across 40-degree crest: start={_position:F3}, end={p:F3}; stopped server pose checked");
                else if (elapsed > 12) Finish($"FAIL crest settling timed out at {p:F3}");
                return;
            }
            if (elapsed > 12)
            {
                Finish($"FAIL crest traversal timed out at {p:F3}");
                return;
            }
            var worldIntent = Mathf.Abs(p.x) > .08f ? (p.x < 0 ? Vector2.right : Vector2.left) : Vector2.up;
            var rotation = GameCamera.Main.transform.rotation;
            var right = CapsuleMotor.CameraRelativeInput(Vector2.right, rotation);
            var forward = CapsuleMotor.CameraRelativeInput(Vector2.up, rotation);
            float x = Vector2.Dot(worldIntent, right), y = Vector2.Dot(worldIntent, forward);
            var state = new KeyboardState();
            if (x > .25f) state.Set(Key.D, true);
            if (x < -.25f) state.Set(Key.A, true);
            if (y > .25f) state.Set(Key.W, true);
            if (y < -.25f) state.Set(Key.S, true);
            InputSystem.QueueStateEvent(Keyboard.current, state);
            return;
        }
        if (elapsed < .95)
        {
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.D));
            return;
        }
        if (!_released)
        {
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            _released = true;
        }
        if (elapsed > 1.3)
        {
            var end = CapsuleMotor.Local.transform.position;
            var planar = end - _position;
            planar.y = 0;
            float distance = Vector3.Dot(planar, _expectedDirection);
            float error = (planar - _expectedDirection * distance).magnitude;
            bool pass = distance > 2.5f && distance < 5f && error < .05f && _scope.ServerAgrees(CapsuleMotor.Local.Snapshot.jumpActivations, CapsuleMotor.Local
                .Snapshot.dashActivations);
            if (pass ||
                elapsed > 3) Finish($"{(pass ? "PASS" : "FAIL")} camera-right keyboard input: {distance:F3} m, sideways error={error:F3}; server checked; start={_position:F3}, end={end:F3}");
        }
    }
    static void Finish(string result)
    {
        EditorApplication.update -= Feed;
        if (Keyboard.current != null) InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
        _last = result;
        _scope?.Finish(result);
        _scope = null;
    }
}
