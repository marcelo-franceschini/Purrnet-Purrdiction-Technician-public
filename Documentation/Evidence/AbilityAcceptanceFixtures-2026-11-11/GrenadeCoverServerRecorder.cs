// Host-side authoritative trace recorder required when the attacking owner is
// the client. Start this before GrenadeCoverFixture.cs; it never sends input.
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

const string key = "AbilityAcceptance.GrenadeCover.";
if (!EditorApplication.isPlaying || !NetworkManager.main || !NetworkManager.main.isServer ||
    !string.IsNullOrEmpty(SessionState.GetString(key + "serverRecorder", "")))
    throw new InvalidOperationException("Start this recorder in the connected host Editor only.");
var group = SessionState.GetString(key + "group", "");
if (string.IsNullOrEmpty(group)) throw new InvalidOperationException("Set the shared case group before arming the recorder.");
var project = ParrelSync.ClonesManager.GetOriginalProjectPath();
var root = Path.Combine(project, "TestResults", "GrenadeCover", group); Directory.CreateDirectory(root);
var serverTracePath = Path.Combine(root, "server-trace.jsonl"); var serverResultPath = Path.Combine(root, "server-result.json");
var owner = CombatActor.Actors.Single(a => a && a.IsPlayer && !a.Identity.isOwner && a.Identity.owner.ToString() == "002");
var target = GameObject.Find("Near Target B")?.GetComponent<CombatActor>();
if (!target) throw new InvalidOperationException("Authoritative client target B missing.");
var baselineCasts = owner.State.activations; var baselineDamage = target.State.damageReceived;
var began = EditorApplication.timeSinceStartup; var lastTick = ulong.MaxValue; var finished = false;
var seen = new HashSet<string>();
var writer = new StreamWriter(new FileStream(serverTracePath, FileMode.Create, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
Action finish = null; EditorApplication.CallbackFunction update = null;
Action<PlayModeStateChange> playChanged = null; AssemblyReloadEvents.AssemblyReloadCallback reload = null;
finish = () => {
    if (finished) return; finished = true;
    try {
        EditorApplication.update -= update; AssemblyReloadEvents.beforeAssemblyReload -= reload; EditorApplication.playModeStateChanged -= playChanged;
        var delta = owner ? owner.State.activations - baselineCasts : uint.MaxValue;
        var damage = target ? target.State.damageReceived - baselineDamage : uint.MaxValue;
        var records = Enumerable.Range(0, CombatTraceHub.Count).Select(i => CombatTraceHub.Newest(i))
            .Where(r => r.server && r.actor == owner.ObjectId && r.definition == AbilityDefinitionId.Grenade && r.activation == baselineCasts + 1 && r.target == target.ObjectId).ToArray();
        bool blocked = records.Any(r => r.hasContact && r.failure == CombatFailure.Placement);
        int effects = records.Count(r => r.effect);
        int active = CombatProjectile.Instances.Count(p => p && p.Snapshot.initialized && p.Snapshot.source.id == owner.ObjectId && p.Snapshot.definition == AbilityDefinitionId.Grenade);
        var result = new { group, owner = owner ? owner.Identity.owner.ToString() : "ended", target = target ? target.ObjectId : 0,
            status = delta == 1 && damage == 0 && blocked && effects == 0 && active == 0 ? "PASS" : "INCOMPLETE",
            castsDelta = delta, targetDamageDelta = damage, blockedTargetContact = blocked, targetContacts = records.Count(r => r.hasContact),
            effects, activeProjectiles = active, trace = serverTracePath, completedUtc = DateTime.UtcNow.ToString("O") };
        writer.Dispose(); File.WriteAllText(serverResultPath, JsonConvert.SerializeObject(result, Formatting.Indented));
    }
    finally { SessionState.EraseString(key + "serverRecorder"); }
};
update = () => {
    try {
        if (!EditorApplication.isPlaying || !owner || !target) { finish(); return; }
        var activation = baselineCasts + 1;
        foreach (var r in Enumerable.Range(0, CombatTraceHub.Count).Select(i => CombatTraceHub.Newest(i))
            .Where(r => r.server && r.actor == owner.ObjectId && r.definition == AbilityDefinitionId.Grenade && r.activation == activation))
        {
            var id = r.tick + ":" + r.ordinal + ":" + r.target + ":" + r.effect;
            if (!seen.Add(id)) continue;
            writer.WriteLine(JsonConvert.SerializeObject(new { server = r.server, tick = r.tick, ordinal = r.ordinal,
                actor = r.actor, life = r.life, activation = r.activation, definition = r.definition.ToString(),
                target = r.target, targetLife = r.targetLife, failure = (byte)r.failure, failureName = r.failure.ToString(),
                hasContact = r.hasContact, effect = r.effect, damage = r.damage, emission = r.emission, pass = r.pass,
                point = new { x = r.point.x, y = r.point.y, z = r.point.z } }));
            if (r.tick > lastTick) lastTick = r.tick;
        }
        var castsDelta = owner.State.activations - baselineCasts;
        int active = CombatProjectile.Instances.Count(p => p && p.Snapshot.initialized && p.Snapshot.source.id == owner.ObjectId && p.Snapshot.definition == AbilityDefinitionId.Grenade);
        bool blocked = seen.Any(s => s.Contains(":" + target.ObjectId + ":False"));
        if (castsDelta == 1 && active == 0 && blocked && EditorApplication.timeSinceStartup - began > .5) { finish(); return; }
        if (EditorApplication.timeSinceStartup - began > 12) finish();
    }
    catch { finish(); }
};
SessionState.SetString(key + "serverRecorder", group); EditorApplication.update += update;
reload = () => finish(); AssemblyReloadEvents.beforeAssemblyReload += reload;
playChanged = state => { if (state == PlayModeStateChange.ExitingPlayMode) finish(); }; EditorApplication.playModeStateChanged += playChanged;
return new { group, owner = owner.Identity.owner.ToString(), target = target.ObjectId, baselineCasts, baselineDamage, serverTracePath, serverResultPath };
