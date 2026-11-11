// Load with `unity command script eval --file ...`, never import into Assets.
// This is an explicit modifier-injection fixture, not a test of modifier delivery.
using System;
using System.IO;
using System.Linq;
using System.Globalization;
using CapsuleGame;
using CapsuleGame.Combat;
using UnityEditor;
using UnityEngine;

const string prefix = "AbilityAcceptance.BindFixture.";
if (!EditorApplication.isPlaying || !CapsuleMotor.Local)
    throw new InvalidOperationException("Connect both peers in Play Mode first.");
if (!string.IsNullOrEmpty(SessionState.GetString(prefix + "active", "")))
    throw new InvalidOperationException("Fixture already active; monitor it or request cancel.");
var owner = SessionState.GetString(prefix + "owner", "");
var plan = SessionState.GetString(prefix + "plan", "expiry");
var interaction = SessionState.GetString(prefix + "interaction", "none");
var group = SessionState.GetString(prefix + "group", "");
if (string.IsNullOrEmpty(owner) || !Guid.TryParseExact(group, "N", out _))
    throw new InvalidOperationException("Set owner and unique group before loading this fixture.");
if (plan != "expiry" && plan != "reapply" && plan != "respawn")
    throw new InvalidOperationException("Unknown fixture plan.");
var world = CapsuleMotor.Local.predictionManager;
var targets = CombatActor.Actors.Where(a => a && a.IsPlayer && a.Manager == world &&
    a.Identity.owner.ToString() == owner).ToArray();
if (targets.Length != 1 || !targets[0].State.Alive)
    throw new InvalidOperationException("Need exactly one living player with the requested owner.");
var target = targets[0];
var motor = target.GetComponent<CapsuleMotor>();
bool authority = world.isServer;
uint originalLife = target.State.life;
uint actorId = target.ObjectId;
var root = Path.Combine(ParrelSync.ClonesManager.GetOriginalProjectPath(), "TestResults", "BindFixture", group);
Directory.CreateDirectory(root);
var role = authority ? "server" : "client";
var path = Path.Combine(root, role + ".tsv");
var writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read), System.Text.Encoding.UTF8, 65536);
writer.AutoFlush = false;
writer.WriteLine("# modifier-injection-fixture; group=" + group + "; plan=" + plan + "; owner=" + owner +
    "; actor=" + actorId + "; project=" + Application.dataPath + "; config=" + ControllerContract.Fingerprint +
    "; server-state=every-forward-tick; client-state=latest-verified-snapshot; client-position=observed-view-transform");
writer.WriteLine("event\tutc\tserver\ttick\tlocalTick\treplay\tverifiedPass\tlife\thealth\tbindUntil\tbound\tx\ty\tz\tjumps\tdashes\tactivations\tdamageReceived\tverifiedTick\tverifiedBindUntil\tverifiedLife\tverifiedHealth\tjumpConsumed\tdashConsumed\tmoveX\tmoveY\tconsumed\tdefinition\tphase\trejections\tlastFailure\thasInputSample\tinputJumpSequence\tinputDashSequence\tinputMoveX\tinputMoveY");
writer.Flush();
double nextFlush = EditorApplication.timeSinceStartup + .25;
int records = 0;
long replayPassesObserved = 0, duplicateSnapshotsSuppressed = 0;
string lastClientSnapshot = null;
bool inputReady = interaction == "none";
ulong firstTick = 0, expectedUntil = 0;
bool reapplied = false, killed = false, done = false;
ulong armAt = world.localTick + 90; // Allow the caller to finish attaching the peer recorder.
double deadline = EditorApplication.timeSinceStartup + 12;
Action hook = null;
EditorApplication.CallbackFunction update = null;
AssemblyReloadEvents.AssemblyReloadCallback reload = null;
Action<PlayModeStateChange> play = null;
Action<string> stop = null;
Action<string> writeSample = null;
stop = reason => {
    if (done) return;
    done = true;
    if (world) world.onAfterPhysicsPass -= hook;
    EditorApplication.update -= update;
    EditorApplication.playModeStateChanged -= play;
    AssemblyReloadEvents.beforeAssemblyReload -= reload;
    try { writer.WriteLine("# end; reason=" + reason + "; records=" + records +
        "; applicationTick=" + firstTick + "; expectedUntil=" + expectedUntil +
        "; replayPassesObserved=" + replayPassesObserved + "; duplicateSnapshotsSuppressed=" + duplicateSnapshotsSuppressed); }
    finally { writer.Dispose(); SessionState.EraseString(prefix + "active"); }
};
writeSample = label => {
    if (done) return;
    if (records >= 8192) { stop("record-limit-INCOMPLETE"); return; }
    var v = motor.verifiedState;
    if (!authority && !v.HasValue) return;
    var m = authority ? motor.Snapshot : v.Value;
    var s = authority ? target.State : m.combat;
    ulong sampleTick = authority ? world.localTickInContext : world.verifiedServerTick;
    var pos = target.transform.position;
    var input = motor.currentInput;
    writer.WriteLine(string.Join("\t", new object[] {label, DateTime.UtcNow.ToString("O"), authority,
        sampleTick, world.localTick, authority && world.isReplaying, !authority || world.isVerified,
        s.life, s.health, s.bindUntil, sampleTick < s.bindUntil,
        pos.x.ToString("R", CultureInfo.InvariantCulture), pos.y.ToString("R", CultureInfo.InvariantCulture),
        pos.z.ToString("R", CultureInfo.InvariantCulture), m.jumpActivations, m.dashActivations,
        s.activations, s.damageReceived, world.verifiedServerTick, v.HasValue ? v.Value.combat.bindUntil : 0,
        v.HasValue ? v.Value.combat.life : 0, v.HasValue ? v.Value.combat.health : 0,
        m.jumpConsumed, m.dashConsumed, m.fallbackMove.x.ToString("R", CultureInfo.InvariantCulture),
        m.fallbackMove.y.ToString("R", CultureInfo.InvariantCulture), s.consumed, s.definition,
        s.phase, s.rejections, s.lastFailure, input.hasSample, input.jumpSequence, input.dashSequence,
        input.move.x.ToString("R", CultureInfo.InvariantCulture), input.move.y.ToString("R", CultureInfo.InvariantCulture)}));
    records++;
};
hook = () => {
    try {
        if (!target || target.ObjectId != actorId) { stop("actor-replaced-INCOMPLETE"); return; }
        // Replays remain counted, but do not consume the evidence budget. The client
        // records acknowledged snapshots once they are published, outside resimulation.
        if (world.isReplaying) { replayPassesObserved++; return; }
        if (!authority) return;
        ulong tick = world.localTickInContext;
        if (authority && !world.isReplaying && tick >= armAt && inputReady) {
            if (firstTick == 0) {
                firstTick = tick;
                ModifierEffects.Apply(ref target.State, ModifierId.Bind, target.Key, tick);
                expectedUntil = tick + 1 + CombatContract.BindTicks;
                writeSample("apply");
            }
            if (plan == "reapply" && !reapplied && tick >= firstTick + 90) {
                ModifierEffects.Apply(ref target.State, ModifierId.Bind, target.Key, tick);
                expectedUntil = tick + 1 + CombatContract.BindTicks;
                reapplied = true;
                writeSample("reapply");
            }
            if (plan == "respawn" && !killed && tick >= firstTick + 60) {
                CombatEffects.Apply(ref target.State, 1000, 0, 0, Vector3.zero, tick);
                killed = true;
                writeSample("fixture-death");
            }
        }
        writeSample("sample");
        if (authority && firstTick != 0 && !world.isReplaying &&
            (plan == "respawn" ? killed && target.State.life != originalLife && target.State.Alive : tick >= expectedUntil + 15))
            stop("completed-no-acceptance-verdict");
    }
    catch (Exception e) { stop("fixture-error-INCOMPLETE: " + e.Message); }
};
update = () => {
    if (!done && EditorApplication.timeSinceStartup >= nextFlush) {
        try { writer.Flush(); nextFlush = EditorApplication.timeSinceStartup + .25; }
        catch (Exception e) { stop("flush-error-INCOMPLETE: " + e.Message); return; }
    }
    // An interaction starts only after its owner driver has selected equipment,
    // warmed neutral input and published readiness. No simulation-tick file I/O.
    if (authority && interaction != "none" && firstTick == 0 && !done) {
        inputReady = false;
        var readyPath = Path.Combine(root, "input-ready.tsv");
        if (File.Exists(readyPath)) {
            try {
                var ready = File.ReadAllText(readyPath).Trim().Split('\t');
                inputReady = ready.Length == 4 && ready[0] == group && ready[1] == owner && ready[2] == interaction &&
                    DateTime.TryParse(ready[3], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var stamp) &&
                    (DateTime.UtcNow - stamp).TotalSeconds >= 0 && (DateTime.UtcNow - stamp).TotalSeconds <= .25;
            }
            catch (IOException) { }
        }
    }
    if (!EditorApplication.isPlaying) stop("play-ended-INCOMPLETE");
    else if (SessionState.GetBool(prefix + "cancel", false)) stop("cancelled-INCOMPLETE");
    else if (EditorApplication.timeSinceStartup >= deadline) stop(authority ? "deadline-INCOMPLETE" : "observation-completed-no-acceptance-verdict");
    else if (!authority) {
        try {
            if (!world || !target || !motor || target.ObjectId != actorId) { stop("actor-replaced-INCOMPLETE"); return; }
            var verified = motor.verifiedState;
            if (!verified.HasValue) return;
            var s = verified.Value.combat;
            var key = string.Join("|", new object[] { world.verifiedServerTick, s.life, s.health,
                s.bindUntil, s.consumed, s.activations });
            if (key == lastClientSnapshot) { duplicateSnapshotsSuppressed++; return; }
            lastClientSnapshot = key;
            writeSample("verified-snapshot");
        }
        catch (Exception e) { stop("snapshot-error-INCOMPLETE: " + e.Message); }
    }
};
reload = () => stop("assembly-reload-INCOMPLETE");
play = state => { if (state == PlayModeStateChange.ExitingPlayMode) stop("play-ended-INCOMPLETE"); };
SessionState.SetString(prefix + "active", group);
SessionState.SetBool(prefix + "cancel", false);
world.onAfterPhysicsPass += hook;
EditorApplication.update += update;
EditorApplication.playModeStateChanged += play;
AssemblyReloadEvents.beforeAssemblyReload += reload;
return new { group, path, owner, actorId, authority, plan, armAt, deadline, fixture = "modifier-injection" };
