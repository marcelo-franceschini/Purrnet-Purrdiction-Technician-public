// External real-input driver. Load once on the tested player's Editor before BindFixture.cs.
// The authoritative recorder and PowerShell runner determine acceptance separately.
using System;
using System.IO;
using System.Linq;
using System.Globalization;
using CapsuleGame;
using CapsuleGame.Combat;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

const string prefix = "AbilityAcceptance.BindFixture.";
var owner = SessionState.GetString(prefix + "owner", "");
var group = SessionState.GetString(prefix + "group", "");
var mode = SessionState.GetString(prefix + "interaction", "none");
if (!EditorApplication.isPlaying || !CapsuleMotor.Local || CapsuleMotor.Local.owner.ToString() != owner)
    throw new InvalidOperationException("Run this driver only on the tested player's connected Editor.");
if (!Guid.TryParseExact(group, "N", out _) ||
    (mode != "movement" && mode != "melee" && mode != "lunge" && mode != "spell"))
    throw new InvalidOperationException("Configure a unique group and a supported input interaction.");
if (!string.IsNullOrEmpty(SessionState.GetString(prefix + "inputActive", "")))
    throw new InvalidOperationException("Input driver already active; monitor that run.");
var pawn = CapsuleMotor.Local;
var reader = pawn.GetComponent<CapsuleInputReader>();
var world = pawn.predictionManager;
var actor = pawn.GetComponent<CombatActor>();
if (!actor.State.Alive || actor.State.bindUntil > world.localTick)
    throw new InvalidOperationException("Start with a living, unbound player.");
var definition = mode == "lunge" ? AbilityDefinitionId.LungeThrust :
    mode == "spell" ? AbilityDefinitionId.ArcaneBolt : AbilityDefinitionId.Slash;
var target = CombatActor.Actors.Where(a => a && a.Manager == world && !a.IsPlayer && a.State.Alive)
    .OrderBy(a => Vector3.Distance(a.transform.position, pawn.transform.position)).FirstOrDefault();
if (!target || !Camera.main) throw new InvalidOperationException("Visible living dummy and camera required.");
var root = Path.Combine(ParrelSync.ClonesManager.GetOriginalProjectPath(), "TestResults", "BindFixture", group);
Directory.CreateDirectory(root);
var path = Path.Combine(root, "input.tsv");
var writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read), System.Text.Encoding.UTF8, 65536);
writer.AutoFlush = false;
NetworkProbeScope scope = null;
try { scope = new NetworkProbeScope("bind-real-input-" + mode); scope.IsolateInputDevices(); }
catch { scope?.Dispose(); writer.Dispose(); throw; }
var hud = UnityEngine.Object.FindAnyObjectByType<SessionOverlay>();
if (hud) { hud.ShowHelp(false); hud.ShowInspector(false); }
writer.WriteLine("# group=" + group + "; owner=" + owner + "; mode=" + mode + "; probe=" + scope.Id +
    "; definition=" + definition + "; fixture=explicit-bind-injection-with-real-owner-input");
writer.WriteLine("event\tutc\ttick\tbindUntil\tfocused\tkeyboardBlocked\tpointerBlocked\tpressCommands\tpressSequence\tserverConsumed\tserverCasts\tserverJumps\tserverDashes\tserverX\tserverZ\tserverDefinition\tleft\tmoveHeld\tframeGapMs\tfreshCaptureReady\tlocalHasSample\tlocalJumpSequence\tlocalDashSequence\tserverTick\tcaptures");
writer.Flush();
double nextFlush = EditorApplication.timeSinceStartup + .25;
double deadline = EditorApplication.timeSinceStartup + 20;
ulong armedTick = 0;
double pressAt = 0;
double previousFrameAt = 0, stableSince = 0, readyWrittenAt = 0, armedAt = 0, maximumGap = 0;
int stableFrames = 0;
double allowedGap = CombatContract.HoldGrace / (double)ControllerContract.TickRate;
uint pressBaseline = 0;
uint previousCaptureCount = reader.CombatDiagnostics.captures;
bool released = false, finished = false;
int records = 0, lastFrame = -1;
EditorApplication.CallbackFunction update = null;
AssemblyReloadEvents.AssemblyReloadCallback reload = null;
Action<PlayModeStateChange> play = null;
Action<string> stop = null;
stop = reason => {
    if (finished) return;
    finished = true;
    EditorApplication.update -= update;
    AssemblyReloadEvents.beforeAssemblyReload -= reload;
    EditorApplication.playModeStateChanged -= play;
    try { writer.WriteLine("# end; reason=" + reason + "; records=" + records + "; armedTick=" + armedTick +
        "; maximumInputFrameGapMs=" + (maximumGap * 1000).ToString("R", CultureInfo.InvariantCulture)); }
    finally {
        writer.Dispose();
        SessionState.EraseString(prefix + "inputActive");
        scope.Finish("COMPLETED input driver: " + reason + "; acceptance evaluated by external runner");
    }
};
update = () => {
    try {
        if (!EditorApplication.isPlaying || !scope.OwnsSamePawn) { stop("owner-or-play-ended-INCOMPLETE"); return; }
        if (SessionState.GetBool(prefix + "cancel", false)) { stop("cancelled-INCOMPLETE"); return; }
        if (EditorApplication.timeSinceStartup >= deadline) { stop("deadline-INCOMPLETE"); return; }
        if (Time.frameCount == lastFrame) return;
        lastFrame = Time.frameCount;
        double now = EditorApplication.timeSinceStartup;
        if (now >= nextFlush) { writer.Flush(); nextFlush = now + .25; }
        double frameGap = previousFrameAt == 0 ? 0 : now - previousFrameAt;
        previousFrameAt = now;
        if (armedTick != 0) {
            maximumGap = Math.Max(maximumGap, frameGap);
            if (frameGap > allowedGap) { stop("input-frame-gap-exceeded-hold-grace-INCOMPLETE"); return; }
        }
        if (records >= 2400) { stop("record-limit-INCOMPLETE"); return; }
        var server = scope.ReadServer();
        var s = pawn.Snapshot.combat;
        uint captureCount = reader.CombatDiagnostics.captures;
        bool captureAdvanced = captureCount != previousCaptureCount;
        previousCaptureCount = captureCount;
        ulong tick = world.localTick;
        bool bound = tick < s.bindUntil;
        if (armedTick == 0 && bound && frameGap > allowedGap) { stop("bind-arrived-during-input-frame-gap-INCOMPLETE"); return; }
        if (armedTick != 0 && !Application.isFocused) { stop("focus-lost-INCOMPLETE"); return; }
        if (armedTick == 0 && s.equippedDefinition != definition) reader.RequestDefinition(definition);
        var screen = Camera.main.WorldToScreenPoint(target.transform.position);
        var pointer = new Vector2(screen.x, screen.y);
        bool pointerBlocked = LabUiInput.PointerBlocked(pointer);
        bool validPointer = screen.z > 0 && screen.x >= 0 && screen.x < Screen.width && screen.y >= 0 && screen.y < Screen.height;
        bool neutralReady = !bound && server != null && Application.isFocused && !LabUiInput.KeyboardBlocked &&
            captureAdvanced && s.equippedDefinition == definition && server.equippedDefinition == definition &&
            s.phase == CastPhase.Ready && Math.Abs((double)tick - server.tick) <= ControllerContract.TickRate / 2;
        if (armedTick == 0 && !bound) {
            if (!neutralReady || frameGap > allowedGap) { stableFrames = 0; stableSince = 0; }
            else { if (stableSince == 0) stableSince = now; stableFrames++; }
            if (stableFrames >= 12 && now - stableSince >= .5 && now - readyWrittenAt >= .1) {
                File.WriteAllText(Path.Combine(root, "input-ready.tsv"), group + "\t" + owner + "\t" + mode + "\t" + DateTime.UtcNow.ToString("O"));
                readyWrittenAt = now;
            }
        }
        if (armedTick == 0 && bound && stableFrames >= 12 && server != null && Application.isFocused &&
            s.equippedDefinition == definition && server.equippedDefinition == definition && s.phase == CastPhase.Ready) {
            if (s.bindUntil <= Math.Max(tick, server.tick) + 70 || LabUiInput.KeyboardBlocked || !validPointer || pointerBlocked) {
                stop("input-window-or-aim-invalid-INCOMPLETE"); return;
            }
            armedTick = tick;
            armedAt = now;
            pressBaseline = reader.CombatDiagnostics.pressCommands;
        }
        bool movement = armedTick != 0 && mode == "movement" && bound && now - armedAt < .35;
        bool left = false;
        if (armedTick != 0 && mode != "movement" && !released) {
            if (pressAt == 0) pressAt = EditorApplication.timeSinceStartup;
            bool captured = reader.CombatDiagnostics.pressCommands > pressBaseline;
            if (!captured && EditorApplication.timeSinceStartup - pressAt > 1) {
                stop("press-not-captured-INCOMPLETE"); return;
            }
            released = captured && EditorApplication.timeSinceStartup - pressAt >= .08;
            left = !released && bound;
        }
        var keyboard = movement ? new KeyboardState(Key.W, Key.LeftShift, Key.Space, Key.LeftCtrl) : new KeyboardState();
        var mouse = new MouseState { position = pointer };
        if (left) mouse = mouse.WithButton(MouseButton.Left);
        InputSystem.QueueStateEvent(Keyboard.current, keyboard);
        InputSystem.QueueStateEvent(Mouse.current, mouse);
        var capture = reader.CombatDiagnostics;
        var localInput = pawn.currentInput;
        if (server != null) {
            writer.WriteLine(string.Join("\t", new object[] { armedTick == 0 ? "waiting" : "input", DateTime.UtcNow.ToString("O"),
                tick, s.bindUntil, Application.isFocused, LabUiInput.KeyboardBlocked, pointerBlocked,
                capture.pressCommands, capture.lastPressSequence, server.consumed, server.casts,
                server.jumps, server.dashes, server.position.x.ToString("R", CultureInfo.InvariantCulture),
                server.position.z.ToString("R", CultureInfo.InvariantCulture), server.equippedDefinition, left, movement,
                (frameGap * 1000).ToString("R", CultureInfo.InvariantCulture), reader.FreshCaptureReady,
                localInput.hasSample, localInput.jumpSequence, localInput.dashSequence, server.tick, capture.captures }));
            records++;
        }
        if (armedTick != 0 && tick >= armedTick + 60) stop("completed-input-no-acceptance-verdict");
    }
    catch (Exception e) { stop("input-driver-error-INCOMPLETE: " + e.Message); }
};
reload = () => stop("assembly-reload-INCOMPLETE");
play = state => { if (state == PlayModeStateChange.ExitingPlayMode) stop("play-ended-INCOMPLETE"); };
SessionState.SetString(prefix + "inputActive", group);
SessionState.SetBool(prefix + "cancel", false);
EditorApplication.update += update;
AssemblyReloadEvents.beforeAssemblyReload += reload;
EditorApplication.playModeStateChanged += play;
return new { group, owner, mode, path, definition, probe = scope.Id, deadline };
