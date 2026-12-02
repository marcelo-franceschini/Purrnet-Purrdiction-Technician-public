// Authoritative half of the Blizzard area death/respawn lifecycle case.
// Start this before BlizzardDeathOwnerFixture.cs; it only injects lethal damage
// after one persistent area is observed and records the cleanup/recovery path.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using CapsuleGame;
using CapsuleGame.Combat;
using PurrNet;
using UnityEditor;
using UnityEngine;
using Newtonsoft.Json;

const string key = "AbilityAcceptance.BlizzardDeath.";
if (!EditorApplication.isPlaying || !NetworkManager.main || !NetworkManager.main.isServer ||
    !string.IsNullOrEmpty(SessionState.GetString(key + "serverActive", "")))
    throw new InvalidOperationException("Start this recorder in the connected host Editor only.");
var group = SessionState.GetString(key + "group", "");
var ownerId = SessionState.GetString(key + "owner", "");
if (string.IsNullOrEmpty(group) || (ownerId != "001" && ownerId != "002"))
    throw new InvalidOperationException("Set shared group and owner before starting the recorder.");
var project = ParrelSync.ClonesManager.GetOriginalProjectPath();
var root = Path.Combine(project, "TestResults", "BlizzardDeath", group); Directory.CreateDirectory(root);
var requestPath = Path.Combine(root, "request.json"); var tracePath = Path.Combine(root, "server.jsonl"); var resultPath = Path.Combine(root, "server-result.json");
var pawnActor = CombatActor.Actors.Single(a => a && a.IsPlayer && a.Identity.owner.ToString() == ownerId);
var world = pawnActor.Manager; var pawn = pawnActor.GetComponent<CapsuleMotor>();
var originalLife = pawnActor.State.life; var baselineCasts = pawnActor.State.activations; var baselineDamage = pawnActor.State.damageDealt;
var began = EditorApplication.timeSinceStartup; var nextFlush = began + .25; var request = false; var deathApplied = false; var done = false;
var lethalTick = 0UL; var areaRemovedTick = 0UL; var respawnTick = 0UL; var originalAreaIds = new HashSet<uint>();
var requestTick = 0UL; var requestActivation = 0u; var areaCountAtRequest = 0;
var writer = new StreamWriter(new FileStream(tracePath, FileMode.CreateNew, FileAccess.Write, FileShare.Read), System.Text.Encoding.UTF8, 65536) { AutoFlush = false };
Action hook = null; EditorApplication.CallbackFunction update = null;
Action<PlayModeStateChange> playChanged = null; AssemblyReloadEvents.AssemblyReloadCallback reload = null;
Action finish = null;
string AreasJson()
{
    var rows = CombatArea.Instances.Where(a => a && a.Snapshot.initialized && a.Snapshot.source.id == pawnActor.ObjectId)
        .Select(a => new { id = a.id.objectId, sourceLife = a.Snapshot.source.life, activation = a.Snapshot.activation,
            pulse = a.Snapshot.pulse, definition = a.Snapshot.definition.ToString() }).ToArray();
    return JsonConvert.SerializeObject(rows);
}
void Write(string stage, ulong tick)
{
    var alive = pawnActor && pawnActor.State.Alive;
    var stale = CombatArea.Instances.Any(a => a && a.Snapshot.initialized && a.Snapshot.source.id == pawnActor.ObjectId &&
        a.Snapshot.source.life == originalLife && a.Snapshot.activation == requestActivation);
    writer.WriteLine(JsonConvert.SerializeObject(new { utc = DateTime.UtcNow.ToString("O"), stage, group, ownerId,
        tick, alive, life = pawnActor ? pawnActor.State.life : 0, health = pawnActor ? pawnActor.State.health : 0,
        deaths = pawnActor ? pawnActor.State.deaths : 0, casts = pawnActor ? pawnActor.State.activations : 0,
        pulses = pawnActor ? pawnActor.State.pulses : 0, damageDealt = pawnActor ? pawnActor.State.damageDealt : 0,
        staleArea = stale, areas = AreasJson() }));
}
finish = () => {
    if (done) return; done = true;
    try {
        if (world) world.onAfterPhysicsPass -= hook;
        EditorApplication.update -= update; EditorApplication.playModeStateChanged -= playChanged; AssemblyReloadEvents.beforeAssemblyReload -= reload;
        bool stale = CombatArea.Instances.Any(a => a && a.Snapshot.initialized && a.Snapshot.source.id == pawnActor.ObjectId &&
            a.Snapshot.source.life == originalLife && a.Snapshot.activation == requestActivation);
        bool pass = request && deathApplied && areaRemovedTick != 0 && areaRemovedTick <= lethalTick + 1 && respawnTick != 0 &&
            areaCountAtRequest == 1 && originalAreaIds.Count == 1 && !stale &&
            pawnActor && pawnActor.State.Alive && pawnActor.State.life == originalLife + 1 &&
            pawnActor.State.activations == baselineCasts + 1 && pawnActor.State.damageDealt == baselineDamage;
        Write("end", pawnActor ? world.localTick : 0);
        writer.Dispose();
        File.WriteAllText(resultPath, JsonConvert.SerializeObject(new { group, ownerId, status = pass ? "PASS" : done ? "INCOMPLETE" : "FAIL",
            request, requestTick, requestActivation, areaCountAtRequest, originalAreaIds = originalAreaIds.ToArray(),
            lethalTick, areaRemovedTick, respawnTick, life = pawnActor ? pawnActor.State.life : 0,
            staleArea = stale, castsDelta = pawnActor ? pawnActor.State.activations - baselineCasts : uint.MaxValue,
            damageDelta = pawnActor ? pawnActor.State.damageDealt - baselineDamage : uint.MaxValue,
            completedUtc = DateTime.UtcNow.ToString("O"), trace = tracePath }, Formatting.Indented));
    }
    finally { SessionState.EraseString(key + "serverActive"); }
};
hook = () => {
    try {
        if (done || !pawnActor || world.isReplaying) return;
        var tick = world.localTickInContext;
        if (request && !deathApplied && tick > requestTick)
        {
            var active = CombatArea.Instances.Where(a => a && a.Snapshot.initialized && a.Snapshot.source.id == pawnActor.ObjectId &&
                a.Snapshot.source.life == originalLife && a.Snapshot.activation == requestActivation && a.Snapshot.definition == AbilityDefinitionId.SustainedBlizzard).ToArray();
            if (!pawnActor.State.Alive || active.Length != 1 || active[0].Snapshot.pulse != 0)
            { Write("pre-lethal-invalid", tick); finish(); return; }
            lethalTick = tick; var lost = CombatEffects.Apply(ref pawnActor.State, 1000, 0, 0, Vector3.zero, tick); deathApplied = lost >= pawnActor.State.health + lost;
            if (!deathApplied) { Write("lethal-application-failed", tick); finish(); return; }
            Write("lethal-applied-before-world-late-pass", tick);
        }
        if (deathApplied)
        {
            bool stale = CombatArea.Instances.Any(a => a && a.Snapshot.initialized && a.Snapshot.source.id == pawnActor.ObjectId &&
                a.Snapshot.source.life == originalLife && a.Snapshot.activation == requestActivation);
            if (!stale && areaRemovedTick == 0) areaRemovedTick = tick;
            if (pawnActor.State.Alive && pawnActor.State.life == originalLife + 1 && respawnTick == 0) respawnTick = tick;
        }
        Write("server-tick", tick);
    }
    catch { finish(); }
};
update = () => {
    try {
        if (!EditorApplication.isPlaying || !pawnActor || !world) { finish(); return; }
        if (EditorApplication.timeSinceStartup >= nextFlush) { writer.Flush(); nextFlush = EditorApplication.timeSinceStartup + .25; }
        if (!request && File.Exists(requestPath))
        {
            var req = JsonConvert.DeserializeObject<Dictionary<string, object>>(File.ReadAllText(requestPath));
            if (req != null && req.TryGetValue("ownerId", out var requestedOwner) && requestedOwner.ToString() == ownerId)
            {
                request = true; requestTick = Convert.ToUInt64(req["requestTick"]); requestActivation = Convert.ToUInt32(req["activation"]);
                var active = CombatArea.Instances.Where(a => a && a.Snapshot.initialized && a.Snapshot.source.id == pawnActor.ObjectId &&
                    a.Snapshot.source.life == originalLife && a.Snapshot.activation == requestActivation && a.Snapshot.definition == AbilityDefinitionId.SustainedBlizzard).ToArray();
                areaCountAtRequest = active.Length; foreach (var a in active) originalAreaIds.Add(a.id.objectId);
                world.onAfterPhysicsPass += hook; Write("request-accepted", world.localTick);
            }
        }
        if (deathApplied && respawnTick != 0 && world.localTick >= respawnTick + 60) { finish(); return; }
        if (EditorApplication.timeSinceStartup - began > 14) finish();
    }
    catch { finish(); }
};
SessionState.SetString(key + "serverActive", group); EditorApplication.update += update;
reload = () => finish(); AssemblyReloadEvents.beforeAssemblyReload += reload;
playChanged = state => { if (state == PlayModeStateChange.ExitingPlayMode) finish(); }; EditorApplication.playModeStateChanged += playChanged;
return new { group, ownerId, actor = pawnActor.ObjectId, originalLife, baselineCasts, baselineDamage, requestPath, tracePath, resultPath };
