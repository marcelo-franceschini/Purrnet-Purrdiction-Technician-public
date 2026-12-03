using System;
using System.IO;
using System.Linq;
using CapsuleGame;
using CapsuleGame.Combat;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

// Separate real scroll input from popup clicks. A popup click is allowed only
// after the popup and the requested row exist, using their current layout.
public static class NetworkAbilitySelectionProbe
{
    enum Phase { Baseline, Reset, StartStep, ReleaseControl, WaitPopup, ReleaseRow, WaitAck, Neutral }
    static NetworkProbeScope _scope;
    static SessionOverlay _hud;
    static DropdownField _dropdown;
    static StreamWriter _ledger;
    static Phase _phase;
    static bool _popup;
    static int _step, _frame;
    static uint _casts;
    static double _deadline;
    static Vector2 _point;
    public static string Result { get; private set; } = "Not run";
    public static string LedgerPath { get; private set; }

    // popup=false tests hardware scroll, popup=true tests actual dropdown clicks.
    public static string Begin(bool popup = false)
    {
        if (NetworkProbeScope.Busy) throw new InvalidOperationException("Another input probe is active.");
        _hud = UnityEngine.Object.FindAnyObjectByType<SessionOverlay>();
        _dropdown = _hud?.Root?.Q<DropdownField>("abilities");
        if (_dropdown == null || _dropdown.choices.Count != 26)
            throw new InvalidOperationException("A rendered 26-choice ability dropdown is required.");
        _scope = new NetworkProbeScope(popup ? "ability-dropdown-live-layout" : "ability-wheel-scroll");
        try
        {
            _scope.IsolateInputDevices();
            _popup = popup;
            _step = 0;
            _phase = Phase.Baseline;
            _frame = Time.frameCount;
            _deadline = EditorApplication.timeSinceStartup + 5;
            var root = System.IO.Path.Combine(ProjectLocation.Root, "TestResults", "AbilityAcceptance");
            Directory.CreateDirectory(root);
            LedgerPath = System.IO.Path.Combine(root, (popup ? "dropdown-" : "scroll-") + Guid.NewGuid().ToString("N") + ".tsv");
            _ledger = new StreamWriter(new FileStream(LedgerPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
            _ledger.WriteLine("utc\tframe\tstep\tphase\tevent\ttarget\tuiIndex\tserverDefinition\tcasts\tx\ty\tpopup\tblocked");
            Result = "Waiting for baseline";
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += PlayChanged;
            AssemblyReloadEvents.beforeAssemblyReload += Reloading;
            return LedgerPath;
        }
        catch
        {
            Finish("FAIL probe setup");
            throw;
        }
    }
    static int Target => _step < 26 ? (_step + 1) % 26 : 51 - _step;
    static VisualElement Popup => _hud.Root.panel.visualTree.Q(className: "unity-base-dropdown");
    static Vector2 ScreenPoint(VisualElement element)
    {
        var center = element.worldBound.center;
        float scale = Screen.width / _hud.Root.worldBound.width;
        return new Vector2(center.x * scale, Screen.height - center.y * scale);
    }
    static void Log(string action, NetworkProbeScope.ServerSample server)
    {
        _ledger
            .WriteLine($"{DateTime.UtcNow:O}\t{Time.frameCount}\t{_step}\t{_phase}\t{action}\t{Target}\t{_dropdown.index}\t{server?.equippedDefinition}\t{server?.casts}\t{_point.x:R}\t{_point.y:R}\t{Popup != null}\t{LabUiInput.PointerBlocked(_point)}");
    }
    static void Queue(bool down = false, float scroll = 0)
    {
        var state = new MouseState { position = _point, scroll = new Vector2(0, scroll) };
        if (down) state = state.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left);
        InputSystem.QueueStateEvent(Mouse.current, state);
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
        _frame = Time.frameCount;
    }
    static void Next(Phase phase)
    {
        _phase = phase;
        _deadline = EditorApplication.timeSinceStartup + 5;
    }
    static void Tick()
    {
        try
        {
            if (!EditorApplication.isPlaying || !_scope.OwnsSamePawn)
            {
                Finish("FAIL session/ownership ended");
                return;
            }
            double now = EditorApplication.timeSinceStartup;
            if (now > _deadline)
            {
                Finish("FAIL timeout at " + _phase + ", step=" + _step);
                return;
            }
            if (!Application.isFocused)
            {
                Finish("INCOMPLETE application focus lost at " + _phase);
                return;
            }
            // Editor callbacks can run repeatedly without a player/input frame.
            if (Time.frameCount <= _frame + 1) return;
            var server = _scope.ReadServer();
            if (server == null) return;
            if (_phase != Phase.Baseline && server.casts != _casts)
            {
                Log("FAIL unexpected cast", server);
                Finish("FAIL unexpected cast at " + _phase + ", step=" + _step + ", casts=" + server.casts + "/" + _casts);
                return;
            }
            switch (_phase)
            {
                case Phase.Baseline:
                    if (server.phase != CastPhase.Ready || Popup != null) return;
                    _casts = server.casts;
                    _point = new Vector2(Screen.width * .25f, Screen.height * .5f);
                    Queue();
                    // Setup alone uses the request API. All 52 tested steps below
                    // use either scroll events or pointer presses, never requests.
                    CapsuleMotor.Local.GetComponent<CapsuleInputReader>().RequestDefinition(AbilityDefinitions.At(0));
                    Log("setup index zero", server);
                    Next(Phase.Reset);
                    return;
                case Phase.Reset:
                    if (!Agrees(0, server)) return;
                    Next(Phase.StartStep);
                    return;
                case Phase.StartStep:
                    if (_popup)
                    {
                        _point = ScreenPoint(_dropdown);
                        if (!LabUiInput.PointerBlocked(_point)) throw new InvalidOperationException("Dropdown control is not UI-blocked.");
                        Log("control down", server);
                        Queue(true);
                        Next(Phase.ReleaseControl);
                    }
                    else
                    {
                        _point = new Vector2(Screen.width * .25f, Screen.height * .5f);
                        if (LabUiInput.PointerBlocked(_point)) throw new InvalidOperationException("Scroll fixture point is UI-blocked.");
                        Log("scroll " + (_step < 26 ? -120 : 120), server);
                        Queue(scroll: _step < 26 ? -120 : 120);
                        Next(Phase.Neutral);
                    }
                    return;
                case Phase.Neutral:
                    Queue();
                    Next(Phase.WaitAck);
                    return;
                case Phase.ReleaseControl:
                    Queue();
                    Next(Phase.WaitPopup);
                    return;
                case Phase.WaitPopup:
                    var menu = Popup;
                    var row = menu?.Query<Label>().ToList().FirstOrDefault(item => item.text == _dropdown.choices[Target]);
                    if (row == null || row.worldBound.width <= 0 || row.worldBound.height <= 0) return;
                    _point = ScreenPoint(row);
                    if (_point.x < 0 || _point.x >= Screen.width || _point.y < 0 || _point.y >= Screen.height)
                        throw new InvalidOperationException("Requested row is offscreen; scroll the popup fixture before clicking.");
                    if (!LabUiInput.PointerBlocked(_point)) throw new InvalidOperationException("Popup row is not UI-blocked.");
                    Log("row down", server);
                    Queue(true);
                    Next(Phase.ReleaseRow);
                    return;
                case Phase.ReleaseRow:
                    Queue();
                    Next(Phase.WaitAck);
                    return;
                case Phase.WaitAck:
                    if (!Agrees(Target, server) || _popup && Popup != null) return;
                    Log("PASS", server);
                    if (++_step == 52)
                    {
                        Finish("PASS " + (_popup ? "dropdown pointer" : "mouse wheel scroll") +
                            ": 26 forward and 26 reverse steps; local/UI/server definitions agree; zero additional casts; ledger=" + LedgerPath);
                        return;
                    }
                    Result = "Running step " + _step;
                    Next(Phase.StartStep);
                    return;
            }
        }
        catch (Exception error)
        {
            Finish("FAIL " + error);
        }
    }
    static bool Agrees(int index, NetworkProbeScope.ServerSample server)
    {
        var expected = AbilityDefinitions.At(index);
        return _dropdown.index == index && server.equippedDefinition == expected &&
            CapsuleMotor.Local.Snapshot.combat.equippedDefinition == expected;
    }
    static void PlayChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingPlayMode) Finish("INCOMPLETE play ended");
    }
    static void Reloading() => Finish("INCOMPLETE assembly reload");
    public static void Abort() => Finish("INCOMPLETE cancelled");
    static void Finish(string result)
    {
        EditorApplication.update -= Tick;
        EditorApplication.playModeStateChanged -= PlayChanged;
        AssemblyReloadEvents.beforeAssemblyReload -= Reloading;
        Result = result;
        try
        {
            _ledger?.WriteLine("END\t" + result);
            _ledger?.Dispose();
        }
        finally
        {
            _ledger = null;
            var scope = _scope;
            _scope = null;
            scope?.Finish(result);
        }
    }
}
