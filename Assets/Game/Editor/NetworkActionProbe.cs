using CapsuleGame;
using PurrNet.Transports;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public static class NetworkActionProbe
{
    static double _start, _blackoutStart, _blackoutEnd;
    static bool _dash, _armed, _blackout, _restored;
    static bool _movement, _stopped, _stationary;
    static Vector3 _stoppedPosition;
    static NetworkProbeScope _scope;
    public static string Result { get; private set; } = "Not run";

    public static void Begin(bool dash = false)
        => BeginInternal(dash, false);
    public static void BeginMovementOutage() => BeginInternal(false, true);
    static void BeginInternal(bool dash, bool movement)
    {
        var scope = new NetworkProbeScope(movement ? "movement-blackout" : dash ? "dash-blackout" : "jump-blackout");
        _scope = scope;
        _dash = dash;
        _movement = movement;
        _stopped = false;
        _stationary = true;
        _armed = _blackout = _restored = false;
        _blackoutStart = _blackoutEnd = 0;
        _start = EditorApplication.timeSinceStartup;
        Result = "Waiting for authoritative baseline";
        EditorApplication.update += Tick;
    }
    static void Tick()
    {
        try
        {
            if (!EditorApplication.isPlaying || !CapsuleMotor.Local || !NetworkProbeScope.Busy || !_scope.OwnsSamePawn)
            {
                Finish("FAIL session/probe/ownership ended");
                return;
            }
            double now = EditorApplication.timeSinceStartup;
            if (!_armed)
            {
                if (_scope.ReadServer() == null)
                {
                    if (now - _start > 5) Finish("FAIL no authoritative baseline");
                    return;
                }
                _start = now;
                _armed = true;
                Result = "Running";
            }
            double elapsed = now - _start;
            if (elapsed < .15) return;
            InputSystem.QueueStateEvent(Keyboard.current, elapsed < .35 ?
                (_movement ? new KeyboardState(Key.D, Key.LeftShift) : new KeyboardState(_dash ? Key.LeftCtrl : Key.Space)) : new KeyboardState());
            if (!_blackout && elapsed > .28)
            {
                var loss = NetworkSimulation.@default;
                loss.simulatePacketLoss = true;
                loss.packetLossChance = 100;
                _scope.SetSimulation(loss);
                _blackoutStart = now;
                _blackout = true;
            }
            if (!_restored && _blackout && now - _blackoutStart >= 2.4)
            {
                _scope.RestoreSimulation();
                _blackoutEnd = now;
                _restored = true;
            }
            if (_movement && _blackout && !_restored && now - _blackoutStart > .5)
            {
                var server = _scope.ReadServer();
                if (server != null)
                {
                    if (!_stopped)
                    {
                        _stoppedPosition = server.position;
                        _stopped = true;
                    }
                    _stationary &= server.missingTime >= ControllerContract.MissingGrace && server.speed < .01f &&
                        Vector3.Distance(server.position, _stoppedPosition) < .02f;
                }
            }
            if (elapsed > 4.2)
            {
                var baseline = _scope.Baseline;
                uint jumps = baseline.jumps + (!_movement && !_dash ? 1u : 0u), dashes = baseline.dashes + (!_movement && _dash ? 1u : 0u);
                var local = CapsuleMotor.Local.Snapshot;
                bool pass = _restored && _blackoutEnd - _blackoutStart >= 2.4 && local.jumpActivations == jumps &&
                    local.dashActivations == dashes && _scope.ServerAgrees(jumps, dashes) && (!_movement || _stopped && _stationary);
                if (pass ||
                    elapsed > 6) Finish($"{(pass ? "PASS" : "FAIL")} {(_movement ? "bounded movement" : _dash ? "single dash" : "single jump")} across blackout; server/client checked");
            }
        }
        catch (System.Exception e)
        {
            Finish("FAIL " + e.Message);
        }
    }
    static void Finish(string result)
    {
        EditorApplication.update -= Tick;
        Result = result;
        _scope?.Finish(result, (float)System.Math.Max(0, _blackoutEnd - _blackoutStart));
        _scope = null;
    }
}
