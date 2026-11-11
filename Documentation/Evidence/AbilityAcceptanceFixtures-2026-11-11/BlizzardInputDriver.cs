// Real held/released input for sustained Blizzard or a clear-flight ConeBreath case.
// No gameplay state is assigned. The file name is retained for existing receipts.
using System;
using System.IO;
using System.Globalization;
using CapsuleGame;
using CapsuleGame.Combat;
using PurrNet;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Newtonsoft.Json;

const string prefix = "AbilityAcceptance.Scenario.";
var group = SessionState.GetString(prefix + "group", "");
var owner = SessionState.GetString(prefix + "owner", "");
var scenario = SessionState.GetString(prefix + "kind", "blizzard-moving-cursor-release");
bool cone = scenario == "cone-breath-release";
if (!cone && scenario != "blizzard-moving-cursor-release") throw new InvalidOperationException("Unknown channel scenario.");
if (!Guid.TryParseExact(group, "N", out _) || !EditorApplication.isPlaying || !CapsuleMotor.Local ||
    CapsuleMotor.Local.owner.ToString() != owner) throw new InvalidOperationException("Run on the tested player's connected Editor.");
var selected = AbilityDefinitions.Get(cone ? AbilityDefinitionId.ConeBreath : AbilityDefinitionId.SustainedBlizzard);
if (!string.IsNullOrEmpty(SessionState.GetString(prefix + "driverActive", "")))
    throw new InvalidOperationException("Scenario input driver already active.");
var pawn = CapsuleMotor.Local;
var reader = pawn.GetComponent<CapsuleInputReader>();
var root = Path.Combine(ParrelSync.ClonesManager.GetOriginalProjectPath(), "TestResults", "AbilityScenarios", group);
Directory.CreateDirectory(root);
var path = Path.Combine(root, "input.jsonl");
var writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read), System.Text.Encoding.UTF8, 65536);
writer.AutoFlush = false;
NetworkProbeScope scope = null;
try { scope = new NetworkProbeScope(scenario); scope.IsolateInputDevices(); }
catch { scope?.Dispose(); writer.Dispose(); throw; }
var hud = UnityEngine.Object.FindAnyObjectByType<SessionOverlay>();
if (hud) { hud.ShowHelp(false); hud.ShowInspector(false); }
Func<Vector3, object> xyz = v => new { x = v.x, y = v.y, z = v.z };
writer.WriteLine(JsonConvert.SerializeObject(new { kind = "header", group, owner, probe = scope.Id, scenario }));
writer.Flush();
double deadline = EditorApplication.timeSinceStartup + 15;
ulong channelTick = 0, releaseTick = 0;
double pressAt = 0;
double previousFrameAt = 0, stableSince = 0, maximumGap = 0, currentGap = 0, nextFlush = 0;
double allowedGap = CombatContract.HoldGrace / (double)ControllerContract.TickRate;
int stableFrames = 0;
uint previousCaptureCount = reader.CombatDiagnostics.captures;
uint baselinePress = reader.CombatDiagnostics.pressCommands;
uint baselineCasts = 0;
bool ready = false, finished = false;
int samples = 0, lastFrame = -1;
Vector3 origin = default, near = default, far = default;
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
    var network = NetworkManager.main;
    try { writer.WriteLine(JsonConvert.SerializeObject(new { kind = "end", group, reason, samples, channelTick, releaseTick,
        utc = DateTime.UtcNow.ToString("O"), maximumInputFrameGapMs = maximumGap * 1000,
        playing = EditorApplication.isPlaying, localPawnPresent = CapsuleMotor.Local != null,
        server = network && network.isServer, clientState = network ? network.clientState.ToString() : "no-network-manager" })); }
    finally {
        writer.Dispose(); SessionState.EraseString(prefix + "driverActive");
        scope.Finish("COMPLETED channel input driver: " + reason + "; acceptance evaluated by external runner");
    }
};
Action<string, bool, Vector3, NetworkProbeScope.ServerSample> trace = (stage, held, aim, server) => {
    var diagnostics = reader.CombatDiagnostics;
    var input = pawn.currentInput;
    writer.WriteLine(JsonConvert.SerializeObject(new { kind = stage == "active" ? "input" : "warmup", index = samples++,
        utc = DateTime.UtcNow.ToString("O"), tick = pawn.predictionManager.localTick,
        channelTick, releaseTick, held, aim = xyz(aim), pressAim = xyz(diagnostics.lastAim),
        pressCommands = diagnostics.pressCommands, pressSequence = diagnostics.lastPressSequence,
        baselinePress, baselineCasts, focused = Application.isFocused, frameGapMs = currentGap * 1000,
        captures = diagnostics.captures, freshCaptureReady = reader.FreshCaptureReady,
        hasLocalInputSample = input.hasSample, capturedChannelHeld = input.combat.channelHeld,
        serverTick = server == null ? 0UL : server.tick,
        serverCasts = server == null ? 0u : server.casts, serverConsumed = server == null ? 0u : server.consumed }));
};
update = () => {
    try {
        if (!EditorApplication.isPlaying || !scope.OwnsSamePawn) { stop("owner-or-play-ended-INCOMPLETE"); return; }
        if (SessionState.GetBool(prefix + "cancel", false)) { stop("cancelled-INCOMPLETE"); return; }
        if (EditorApplication.timeSinceStartup >= deadline || samples >= 2400) { stop("deadline-or-limit-INCOMPLETE"); return; }
        if (Time.frameCount == lastFrame) return;
        lastFrame = Time.frameCount;
        double now = EditorApplication.timeSinceStartup;
        currentGap = previousFrameAt == 0 ? 0 : now - previousFrameAt;
        previousFrameAt = now;
        if (ready) {
            maximumGap = Math.Max(maximumGap, currentGap);
            if (currentGap > allowedGap) { stop("input-frame-gap-exceeded-hold-grace-INCOMPLETE"); return; }
        }
        if (now >= nextFlush) { writer.Flush(); nextFlush = now + .25; }
        var server = scope.ReadServer();
        var state = pawn.Snapshot.combat;
        ulong tick = pawn.predictionManager.localTick;
        if (!ready && state.equippedDefinition != selected.key)
            reader.RequestDefinition(selected.key);
        uint captureCount = reader.CombatDiagnostics.captures;
        bool captureAdvanced = captureCount != previousCaptureCount;
        previousCaptureCount = captureCount;
        if (!ready) {
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = Mouse.current.position.ReadValue() });
            // Serialize the same trace shape under neutral input, before a Press can
            // start the channel. Require a sustained sequence of actual captures.
            trace("warmup", false, Vector3.zero, server);
            if (server == null || !Application.isFocused || LabUiInput.KeyboardBlocked ||
                server.equippedDefinition != selected.key ||
                state.equippedDefinition != selected.key ||
                server.phase != CastPhase.Ready || state.phase != CastPhase.Ready ||
                !captureAdvanced || currentGap > allowedGap || Math.Abs((double)tick - server.tick) > ControllerContract.TickRate / 2 ||
                Vector3.Distance(server.position, pawn.transform.position) > .05f ||
                (cone && (state.external.sqrMagnitude > .0001f || pawn.HorizontalSpeed > .01f))) {
                stableFrames = 0; stableSince = 0; return;
            }
            if (stableSince == 0) stableSince = now;
            stableFrames++;
            if (stableFrames < 12 || now - stableSince < .5) return;
            origin = pawn.transform.position;
            Vector3 forward = Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up).normalized;
            bool found = false;
            var directions = cone ? new float[] { 0, 30, -30, 60, -60, 90, -90, 120, -120, 150, -150, 180 } :
                new float[] { 0, 30, -30, 60, -60, 90, -90 };
            foreach (float angle in directions) {
                var facing = Quaternion.AngleAxis(angle, Vector3.up) * forward;
                var right = Vector3.Cross(Vector3.up, facing).normalized;
                if (!Physics.Raycast(origin + facing * 3 - right * 1.5f + Vector3.up * 4, Vector3.down,
                    out var first, 8, ControllerContract.WorldMask) ||
                    !Physics.Raycast(origin + facing * 5 + right * 1.5f + Vector3.up * 4, Vector3.down,
                    out var second, 8, ControllerContract.WorldMask)) continue;
                if (!AbilitySimulation.ValidPlacement(origin, first.point, selected.spec.range) ||
                    !AbilitySimulation.ValidPlacement(origin, second.point, selected.spec.range)) continue;
                if (cone) {
                    bool clear = true;
                    var source = pawn.GetComponent<CombatActor>();
                    var direction = AbilitySimulation.Direction(origin, first.point);
                    for (int emission = 0; emission < selected.EmissionCount; emission++) {
                        var ray = CombatProjectile.EmissionDirection(direction, selected, emission);
                        // A single cast only tests the present pose. Protect the
                        // entire dummy home/movement/respawn envelope as well.
                        foreach (var candidate in CombatActor.Actors) {
                            if (!candidate || candidate.Manager != pawn.predictionManager || candidate == source ||
                                !CombatContract.CanTarget(source, candidate) || !candidate.hurtbox || !candidate.hurtbox.Collider) continue;
                            var dummy = candidate.GetComponent<CombatDummy>();
                            var home = dummy ? dummy.currentState.home : candidate.transform.position;
                            var collider = candidate.hurtbox.Collider;
                            var bounds = collider.bounds;
                            var center = home + collider.transform.TransformPoint(collider.center) - candidate.transform.position;
                            var scale = collider.transform.lossyScale;
                            float hull = Mathf.Max(bounds.extents.magnitude, collider.height * .5f * Mathf.Max(scale.x, scale.y, scale.z));
                            float movement = dummy && dummy.Moving ? 2.1f : 0f;
                            float drift = Vector3.Distance(home, candidate.transform.position);
                            float knock = candidate.State.external.magnitude * 2;
                            float protectedRadius = Mathf.Max(movement, drift) + knock + hull + selected.spec.radius + .05f;
                            var launch = origin + Vector3.up;
                            var closest = launch + ray * Mathf.Clamp(Vector3.Dot(center - launch, ray), 0, selected.spec.range);
                            if (Vector3.Distance(center, closest) <= protectedRadius) clear = false;
                        }
                        foreach (var contact in Physics.SphereCastAll(origin + Vector3.up, selected.spec.radius,
                            ray, selected.spec.range, CombatContract.HitMask, QueryTriggerInteraction.Collide)) {
                            var hurt = contact.collider.GetComponent<Hurtbox>();
                            if (hurt && hurt.Actor && (hurt.Actor == source || !CombatContract.CanTarget(source, hurt.Actor))) continue;
                            clear = false;
                        }
                    }
                    if (!clear) continue;
                }
                bool visible = true;
                foreach (var p in new Vector3[] { first.point, second.point }) {
                    var screenPoint = Camera.main.WorldToScreenPoint(p);
                    if (screenPoint.z <= 0 || screenPoint.x < 0 || screenPoint.x >= Screen.width ||
                        screenPoint.y < 0 || screenPoint.y >= Screen.height ||
                        LabUiInput.PointerBlocked(new Vector2(screenPoint.x, screenPoint.y))) visible = false;
                }
                if (!visible) continue;
                near = first.point; far = second.point; found = true; break;
            }
            if (!found) { stop(cone ? "no-valid-visible-clear-flight-endpoints-INCOMPLETE" : "no-valid-visible-cursor-endpoints-INCOMPLETE"); return; }
            baselineCasts = server.casts;
            baselinePress = reader.CombatDiagnostics.pressCommands;
            pressAt = EditorApplication.timeSinceStartup;
            ready = true;
        }
        if (!Application.isFocused) { stop("focus-lost-INCOMPLETE"); return; }
        if (channelTick != 0 && releaseTick == 0 && server != null && server.casts > baselineCasts &&
            (server.phase == CastPhase.Ready || server.phase == CastPhase.Recovery)) {
            stop("channel-ended-before-release-needs-investigation-INCOMPLETE"); return;
        }
        if (channelTick == 0 && state.phase == CastPhase.Channel) channelTick = tick;
        ulong elapsed = channelTick == 0 || tick < channelTick ? 0 : tick - channelTick;
        // Start stationary, then jump the valid cursor endpoint, then hold it stationary again.
        Vector3 aim = cone || elapsed < 15 ? near : far;
        if (channelTick != 0 && elapsed >= (cone ? 37UL : 75UL) && releaseTick == 0) releaseTick = tick;
        bool held = releaseTick == 0;
        var screen = Camera.main.WorldToScreenPoint(aim);
        var pointer = new Vector2(screen.x, screen.y);
        if (screen.z <= 0 || screen.x < 0 || screen.x >= Screen.width || screen.y < 0 || screen.y >= Screen.height ||
            LabUiInput.KeyboardBlocked || LabUiInput.PointerBlocked(pointer)) { stop("cursor-offscreen-or-blocked-INCOMPLETE"); return; }
        bool captured = reader.CombatDiagnostics.pressCommands > baselinePress;
        if (!captured && EditorApplication.timeSinceStartup - pressAt >= 1) { stop("press-not-captured-INCOMPLETE"); return; }
        if (channelTick == 0 && EditorApplication.timeSinceStartup - pressAt >= 4) { stop("channel-not-observed-INCOMPLETE"); return; }
        var mouse = new MouseState { position = pointer };
        if (held) mouse = mouse.WithButton(MouseButton.Left);
        InputSystem.QueueStateEvent(Mouse.current, mouse);
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
        trace("active", held, aim, server);
        if (releaseTick != 0 && tick >= releaseTick + 45) stop("completed-input-no-acceptance-verdict");
    }
    catch (Exception e) { stop("driver-error-INCOMPLETE: " + e.Message); }
};
reload = () => stop("assembly-reload-INCOMPLETE");
play = s => { if (s == PlayModeStateChange.ExitingPlayMode) stop("play-ended-INCOMPLETE"); };
SessionState.SetString(prefix + "driverActive", group);
SessionState.SetBool(prefix + "cancel", false);
EditorApplication.update += update;
AssemblyReloadEvents.beforeAssemblyReload += reload;
EditorApplication.playModeStateChanged += play;
return new { group, owner, path, probe = scope.Id, deadline };
