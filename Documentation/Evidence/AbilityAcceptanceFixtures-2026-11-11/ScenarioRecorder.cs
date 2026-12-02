// Bounded read-only simulation recorder. Both peers use the same group and tested owner.
using System;
using System.IO;
using System.Linq;
using CapsuleGame;
using CapsuleGame.Combat;
using PurrNet;
using UnityEditor;
using UnityEngine;
using Newtonsoft.Json;

const string prefix = "AbilityAcceptance.Scenario.";
var group = SessionState.GetString(prefix + "group", "");
var owner = SessionState.GetString(prefix + "owner", "");
if (!Guid.TryParseExact(group, "N", out _) || !EditorApplication.isPlaying || !CapsuleMotor.Local)
    throw new InvalidOperationException("Configure a unique group and connect both peers first.");
if (!string.IsNullOrEmpty(SessionState.GetString(prefix + "recorderActive", "")))
    throw new InvalidOperationException("Scenario recorder already active.");
var world = CapsuleMotor.Local.predictionManager;
var actor = CombatActor.Actors.Single(a => a && a.Manager == world && a.IsPlayer && a.Identity.owner.ToString() == owner);
var root = Path.Combine(ParrelSync.ClonesManager.GetOriginalProjectPath(), "TestResults", "AbilityScenarios", group);
Directory.CreateDirectory(root);
var role = world.isServer ? "server" : "client";
var path = Path.Combine(root, role + ".jsonl");
var writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read), System.Text.Encoding.UTF8, 65536);
writer.AutoFlush = false;
Func<Vector3, object> xyz = v => new { x = v.x, y = v.y, z = v.z };
// Prime contracts for nonempty object arrays before any gesture. Otherwise the
// first spawned area/projectile can introduce cold serialization work mid-cast.
var warmShot = new { id = 0u, source = default(ActorKey), activation = 0u, pulse = 0u, emission = (byte)0,
    definition = "", position = xyz(Vector3.zero), direction = xyz(Vector3.zero), left = 0,
    travelled = 0f, initialized = false, lastStepTick = 0UL };
var warmArea = new { id = 0u, source = default(ActorKey), activation = 0u, pulse = 0u,
    definition = "", position = xyz(Vector3.zero), nextPulse = 0UL, expires = 0UL, lastStepTick = 0UL, initialized = false };
JsonConvert.SerializeObject(new[] { warmShot });
JsonConvert.SerializeObject(new[] { warmArea });
writer.WriteLine(JsonConvert.SerializeObject(new { kind = "header", group, owner, role, project = Application.dataPath,
    configuration = ControllerContract.Fingerprint,
    point = world.isServer ? "onAfterPhysicsPass-before-world-late-pass" : "editor-update-verified-snapshot-change",
    clientObjects = "observed-predicted-objects-not-a-verified-object-snapshot", utc = DateTime.UtcNow.ToString("O"),
    actorId = actor.ObjectId, readOnly = true }));
writer.Flush();
double nextFlush = EditorApplication.timeSinceStartup + .25;
double deadline = EditorApplication.timeSinceStartup + 22;
int records = 0;
long replayPassesObserved = 0, duplicateSnapshotsSuppressed = 0;
string lastClientSnapshot = null;
bool done = false;
Action hook = null;
Action capture = null;
EditorApplication.CallbackFunction update = null;
AssemblyReloadEvents.AssemblyReloadCallback reload = null;
Action<PlayModeStateChange> play = null;
Action<string> stop = null;
stop = reason => {
    if (done) return;
    done = true;
    if (world) world.onAfterPhysicsPass -= hook;
    EditorApplication.update -= update;
    AssemblyReloadEvents.beforeAssemblyReload -= reload;
    EditorApplication.playModeStateChanged -= play;
    var network = NetworkManager.main;
    try { writer.WriteLine(JsonConvert.SerializeObject(new { kind = "end", group, reason, records,
        utc = DateTime.UtcNow.ToString("O"), playing = EditorApplication.isPlaying, actorPresent = actor != null,
        localPawnPresent = CapsuleMotor.Local != null, server = network && network.isServer,
        clientState = network ? network.clientState.ToString() : "no-network-manager",
        replayPassesObserved, duplicateSnapshotsSuppressed })); }
    finally { writer.Dispose(); SessionState.EraseString(prefix + "recorderActive"); }
};
capture = () => {
    try {
        if (!actor || !actor.Manager) { stop("actor-ended-INCOMPLETE"); return; }
        if (records >= 12000) { stop("record-limit-INCOMPLETE"); return; }
        var motor = actor.GetComponent<CapsuleMotor>();
        var verified = motor.verifiedState;
        if (!world.isServer && !verified.HasValue) return;
        var s = world.isServer ? actor.State : verified.Value.combat;
        var input = motor.currentInput;
        var targets = CombatActor.Actors.Where(a => a && a.Manager == world && !a.IsPlayer && a.State.initialized)
            .Select(a => new { id = a.ObjectId, life = a.State.life, health = a.State.health,
                damageReceived = a.State.damageReceived, position = xyz(a.transform.position),
                moving = a.GetComponent<CombatDummy>() && a.GetComponent<CombatDummy>().Moving,
                home = xyz(a.GetComponent<CombatDummy>() ? a.GetComponent<CombatDummy>().currentState.home : a.transform.position) }).ToArray();
        var shots = CombatProjectile.Instances.Where(p => p && p.predictionManager == world && p.Snapshot.source.id == actor.ObjectId)
            .Select(p => new { id = (uint)p.id.objectId, source = p.Snapshot.source, activation = p.Snapshot.activation,
                pulse = p.Snapshot.pulse, emission = p.Snapshot.emission, definition = p.Snapshot.definition.ToString(),
                position = xyz(p.transform.position), direction = xyz(p.Snapshot.direction), left = p.Snapshot.left,
                travelled = p.Snapshot.travelled, initialized = p.Snapshot.initialized, lastStepTick = p.Snapshot.lastStepTick }).ToArray();
        var areas = CombatArea.Instances.Where(a => a && a.predictionManager == world && a.Snapshot.source.id == actor.ObjectId)
            .Select(a => new { id = (uint)a.id.objectId, source = a.Snapshot.source, activation = a.Snapshot.activation,
                pulse = a.Snapshot.pulse, definition = a.Snapshot.definition.ToString(), position = xyz(a.transform.position),
                nextPulse = a.Snapshot.nextPulse, expires = a.Snapshot.expires, lastStepTick = a.Snapshot.lastStepTick,
                initialized = a.Snapshot.initialized }).ToArray();
        writer.WriteLine(JsonConvert.SerializeObject(new { kind = "sample", index = records++, utc = DateTime.UtcNow.ToString("O"),
            tick = world.isServer ? world.localTickInContext : world.verifiedServerTick,
            localTick = world.localTick, verifiedTick = world.verifiedServerTick,
            replay = world.isServer && world.isReplaying, verifiedPass = !world.isServer || world.isVerified,
            id = actor.ObjectId, life = s.life,
            health = s.health, position = xyz(actor.transform.position), aim = xyz(s.aim), direction = xyz(s.direction),
            definition = s.definition.ToString(), equipped = s.equippedDefinition.ToString(), phase = s.phase.ToString(),
            consumed = s.consumed, activations = s.activations, pulses = s.pulses, hits = s.hits,
            damageDealt = s.damageDealt, nextPulse = s.nextPulse, startTick = s.startTick, phaseUntil = s.phaseUntil,
            rejections = s.rejections, lastFailure = s.lastFailure.ToString(),
            missingInputTicks = s.missing, stunUntil = s.stunUntil, silenceUntil = s.silenceUntil,
            hasInputSample = input.hasSample, channelHeld = input.combat.channelHeld,
            inputJumpSequence = input.jumpSequence, inputDashSequence = input.dashSequence,
            commandCount = input.combat.count,
            firstCommand = input.combat.count > 0 ? input.combat.Get(0).trigger.ToString() : "none",
            firstCommandSequence = input.combat.count > 0 ? input.combat.Get(0).sequence : 0,
            secondCommand = input.combat.count > 1 ? input.combat.Get(1).trigger.ToString() : "none",
            secondCommandSequence = input.combat.count > 1 ? input.combat.Get(1).sequence : 0,
            verifiedLife = verified.HasValue ? verified.Value.combat.life : 0,
            verifiedActivations = verified.HasValue ? verified.Value.combat.activations : 0,
            shots, areas, targets }));
    }
    catch (Exception e) { stop("recorder-error-INCOMPLETE: " + e.Message); }
};
hook = () => {
    if (world.isReplaying) { replayPassesObserved++; return; }
    if (world.isServer) capture();
};
update = () => {
    if (!done && EditorApplication.timeSinceStartup >= nextFlush) {
        try { writer.Flush(); nextFlush = EditorApplication.timeSinceStartup + .25; }
        catch (Exception e) { stop("flush-error-INCOMPLETE: " + e.Message); return; }
    }
    if (!EditorApplication.isPlaying || !world) stop("play-or-world-ended-INCOMPLETE");
    else if (SessionState.GetBool(prefix + "cancel", false)) stop("cancelled-INCOMPLETE");
    else if (EditorApplication.timeSinceStartup >= deadline) stop("observation-completed-no-acceptance-verdict");
    else if (!world.isServer) {
        try {
            if (!actor || !actor.Manager) { stop("actor-ended-INCOMPLETE"); return; }
            var verified = actor.GetComponent<CapsuleMotor>().verifiedState;
            if (!verified.HasValue) return;
            var s = verified.Value.combat;
            var key = string.Join("|", new object[] { world.verifiedServerTick, s.life, s.activations,
                s.phase, s.consumed, s.health });
            if (key == lastClientSnapshot) { duplicateSnapshotsSuppressed++; return; }
            lastClientSnapshot = key;
            capture();
        }
        catch (Exception e) { stop("snapshot-error-INCOMPLETE: " + e.Message); }
    }
};
reload = () => stop("assembly-reload-INCOMPLETE");
play = state => { if (state == PlayModeStateChange.ExitingPlayMode) stop("play-ended-INCOMPLETE"); };
SessionState.SetString(prefix + "recorderActive", group);
SessionState.SetBool(prefix + "cancel", false);
world.onAfterPhysicsPass += hook;
EditorApplication.update += update;
AssemblyReloadEvents.beforeAssemblyReload += reload;
EditorApplication.playModeStateChanged += play;
return new { group, owner, role, path, deadline, readOnly = true };
