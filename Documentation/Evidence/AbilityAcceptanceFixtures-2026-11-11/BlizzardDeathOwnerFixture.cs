// Owner-side normal-input driver and reconciliation observer for sustained
// Blizzard death/respawn cleanup. Run the matching server fixture first.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using CapsuleGame;
using CapsuleGame.Combat;
using PurrNet;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Newtonsoft.Json;

const string key = "AbilityAcceptance.BlizzardDeath.";
if (!EditorApplication.isPlaying || !CapsuleMotor.Local || NetworkProbeScope.Busy ||
    !string.IsNullOrEmpty(SessionState.GetString(key + "ownerActive", "")))
    throw new InvalidOperationException("A connected owned player in Play Mode and an idle probe are required.");
var group = SessionState.GetString(key + "group", ""); var requestedOwner = SessionState.GetString(key + "owner", "");
if (string.IsNullOrEmpty(group) || string.IsNullOrEmpty(requestedOwner)) throw new InvalidOperationException("Set shared group and owner first.");
var pawn = CapsuleMotor.Local; var actor = CombatActor.Actors.Single(a => a && a.Manager == pawn.predictionManager && a.IsPlayer && a.Identity.isOwner);
if (pawn.owner.ToString() != requestedOwner) throw new InvalidOperationException("Owner allocation changed; no gesture sent.");
var reader = pawn.GetComponent<CapsuleInputReader>(); var role = NetworkManager.main.isServer ? "host" : "client";
var targetName = NetworkManager.main.isServer ? "Near Target A" : "Near Target B"; var targetObject = GameObject.Find(targetName);
if (!reader || !Camera.main || !targetObject) throw new InvalidOperationException("Input/camera/target preflight failed.");
var project = ParrelSync.ClonesManager.GetOriginalProjectPath(); var root = Path.Combine(project, "TestResults", "BlizzardDeath", group);
Directory.CreateDirectory(root); var requestPath = Path.Combine(root, "request.json"); var tracePath = Path.Combine(root, role + ".jsonl");
var resultPath = Path.Combine(root, role + "-result.json"); var serverResultPath = Path.Combine(root, "server-result.json");
var fixturePath = Path.Combine(project, "Documentation", "Evidence", "AbilityAcceptanceFixtures-2026-11-11", "BlizzardDeathOwnerFixture.cs");
var fixtureHash = BitConverter.ToString(System.Security.Cryptography.SHA256.Create().ComputeHash(File.ReadAllBytes(fixturePath))).Replace("-", "").ToLowerInvariant();
string SourceDigestAt(string rootPath)
{
    var roots = new[] { "Assets", "Scripts", "ProjectSettings", "Packages/dev.purrnet.purrdiction" };
    var files = roots.SelectMany(relative => Directory.GetFiles(Path.Combine(rootPath, relative), "*", SearchOption.AllDirectories))
        .Select(path => Path.GetRelativePath(rootPath, path).Replace('\\', '/'))
        .Concat(new[] { "Packages/manifest.json", "Packages/packages-lock.json" }).OrderBy(path => path, StringComparer.Ordinal).ToArray();
    using var sha = System.Security.Cryptography.SHA256.Create(); using var bytes = new MemoryStream();
    using (var writer = new BinaryWriter(bytes, System.Text.Encoding.UTF8, true))
    { writer.Write("all-assets+scripts+project-settings+embedded-sdk-v4"); foreach (var relative in files) { var data=File.ReadAllBytes(Path.Combine(rootPath,relative.Replace('/',Path.DirectorySeparatorChar)));writer.Write(relative);writer.Write(data.Length);writer.Write(data); } }
    return BitConverter.ToString(sha.ComputeHash(bytes.ToArray())).Replace("-", "").ToLowerInvariant();
}
var trace = new StreamWriter(new FileStream(tracePath, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
var scope = new NetworkProbeScope("blizzard-area-death-respawn"); scope.IsolateInputDevices();
var baseline = scope.ReadServer(); var pressBaseline = reader.CombatDiagnostics.pressCommands;
var aimPixel = Vector2.zero; var pressed = false; var released = false; var requested = false; var finished = false;
var begin = EditorApplication.timeSinceStartup; var requestTick = 0UL; var originalLife = 0u; var originalActivation = 0u;
var oldAreaIds = new HashSet<uint>(); var maxAreaCount = 0; var priorFrame = Time.frameCount; var status = "INCOMPLETE"; var detail = "waiting-baseline";
Action finish = null; EditorApplication.CallbackFunction update = null; Action<PlayModeStateChange> playChanged = null; AssemblyReloadEvents.AssemblyReloadCallback reload = null;
void Write(string stage, NetworkProbeScope.ServerSample server)
{
    var areas = CombatArea.Instances.Where(a => a && a.Snapshot.initialized && a.Snapshot.source.id == actor.ObjectId)
        .Select(a => new { id = a.id.objectId, sourceLife = a.Snapshot.source.life, activation = a.Snapshot.activation,
            pulse = a.Snapshot.pulse, definition = a.Snapshot.definition.ToString() }).ToArray();
    var current = areas.Count(a => a.sourceLife == originalLife && a.activation == originalActivation && a.definition == "SustainedBlizzard");
    maxAreaCount = Math.Max(maxAreaCount, current);
    trace.WriteLine(JsonConvert.SerializeObject(new { utc = DateTime.UtcNow.ToString("O"), stage, group, owner = requestedOwner, role,
        tick = server?.tick ?? 0, serverFresh = server != null, serverLife = server?.life ?? 0, serverHealth = server?.health ?? 0,
        serverCasts = server?.casts ?? 0, serverPulses = server?.pulses ?? 0, serverDamage = server?.damageDealt ?? 0,
        localLife = pawn.Snapshot.combat.life, localHealth = pawn.Snapshot.combat.health, localPhase = pawn.Snapshot.combat.phase.ToString(),
        localCasts = pawn.Snapshot.combat.activations, localPulses = pawn.Snapshot.combat.pulses,
        localPresses = reader.CombatDiagnostics.pressCommands - pressBaseline, activeOldAreas = current, areas }));
}
finish = () => {
    if (finished) return; finished = true;
    try {
        EditorApplication.update -= update; AssemblyReloadEvents.beforeAssemblyReload -= reload; EditorApplication.playModeStateChanged -= playChanged;
        if (Mouse.current != null) InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = aimPixel });
        var server = scope.ReadServer(); Write("end", server); trace.Dispose();
        var serverPass = false; string serverDetail = "missing-server-result";
        if (File.Exists(serverResultPath))
        {
            var sr = JsonConvert.DeserializeObject<Dictionary<string, object>>(File.ReadAllText(serverResultPath));
            serverPass = sr != null && sr.TryGetValue("status", out var s) && s.ToString() == "PASS";
            serverDetail = sr == null ? "invalid-server-result" : JsonConvert.SerializeObject(sr);
        }
        bool ownerPass = requested && released && server != null && server.life == originalLife + 1 && server.health == CombatContract.Health &&
            pawn.Snapshot.combat.life == server.life && pawn.Snapshot.combat.Alive && server.casts == originalActivation && server.damageDealt == baseline?.damageDealt;
        if (status != "INCOMPLETE") { status = ownerPass && serverPass && maxAreaCount == 1 ? "PASS" : "FAIL";
            detail = "serverCleanup=" + serverPass + ";server=" + serverDetail + ";reconciledLife=" + (server?.life ?? 0) +
                ";localLife=" + pawn.Snapshot.combat.life + ";maxOldAreaCount=" + maxAreaCount + ";oldAreaIds=" + string.Join(",", oldAreaIds); }
        File.WriteAllText(resultPath, JsonConvert.SerializeObject(new { group, owner = requestedOwner, role, status, detail,
            sourceDigest = SourceDigestAt(project), fixturePath = "Documentation/Evidence/AbilityAcceptanceFixtures-2026-11-11/BlizzardDeathOwnerFixture.cs",
            fixtureSha256 = fixtureHash, serverResult = serverResultPath, trace = tracePath, completedUtc = DateTime.UtcNow.ToString("O") }, Formatting.Indented));
    }
    catch (Exception error) { try { trace.Dispose(); } catch { } File.WriteAllText(resultPath, JsonConvert.SerializeObject(new { group, owner = requestedOwner, role, status = "INCOMPLETE", detail = "finalize:" + error.GetType().Name + ":" + error.Message, trace = tracePath }, Formatting.Indented)); }
    finally { SessionState.EraseString(key + "ownerActive"); }
};
update = () => {
    try {
        if (!EditorApplication.isPlaying || !pawn || !actor || !NetworkManager.main || !string.Equals(pawn.owner.ToString(), requestedOwner, StringComparison.Ordinal))
        { status = "INCOMPLETE"; detail = "session-owner-ended"; finish(); return; }
        if (Time.frameCount == priorFrame) return; priorFrame = Time.frameCount;
        if (EditorApplication.timeSinceStartup - begin > 12) { status = "INCOMPLETE"; detail = "timeout"; finish(); return; }
        if (!Application.isFocused) { status = "INCOMPLETE"; detail = "focus-lost"; finish(); return; }
        var server = scope.ReadServer(); if (baseline == null && server != null) baseline = server;
        if (baseline == null) { Write("waiting-baseline", null); return; }
        if (originalLife == 0) { originalLife = server.life; originalActivation = baseline.casts + 1; }
        if (!pressed)
        {
            if (server.phase != CastPhase.Ready || server.equippedDefinition != AbilityDefinitionId.SustainedBlizzard)
            { InputSystem.QueueStateEvent(Mouse.current, new MouseState()); reader.RequestDefinition(AbilityDefinitionId.SustainedBlizzard); Write("selecting", server); return; }
            var screen = Camera.main.WorldToScreenPoint(targetObject.transform.position + Vector3.up);
            if (screen.z <= 0 || screen.x < 0 || screen.x >= Screen.width || screen.y < 0 || screen.y >= Screen.height ||
                LabUiInput.PointerBlocked(new Vector2(screen.x, screen.y))) { status = "INCOMPLETE"; detail = "target-offscreen-or-blocked"; finish(); return; }
            aimPixel = new Vector2(screen.x, screen.y);
            if (!Physics.Raycast(Camera.main.ScreenPointToRay(aimPixel), out var ground, 200, ControllerContract.WorldMask, QueryTriggerInteraction.Ignore) ||
                !AbilitySimulation.ValidPlacement(pawn.transform.position, ground.point, AbilityDefinitions.Get(AbilityDefinitionId.SustainedBlizzard).spec.range))
            { status = "INCOMPLETE"; detail = "aim-preflight-failed"; finish(); return; }
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = aimPixel }.WithButton(MouseButton.Left));
            pressed = true; status = "RUNNING"; Write("press", server); return;
        }
        InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = aimPixel }.WithButton(MouseButton.Left));
        var localAreas = CombatArea.Instances.Where(a => a && a.Snapshot.initialized && a.Snapshot.source.id == actor.ObjectId &&
            a.Snapshot.source.life == originalLife && a.Snapshot.activation == originalActivation && a.Snapshot.definition == AbilityDefinitionId.SustainedBlizzard).ToArray();
        foreach (var area in localAreas) oldAreaIds.Add(area.id.objectId);
        if (!requested && server != null && server.phase == CastPhase.Channel && server.equippedDefinition == AbilityDefinitionId.SustainedBlizzard && localAreas.Length == 1 && localAreas[0].Snapshot.pulse == 0)
        {
            requestTick = server.tick; requested = true;
            File.WriteAllText(requestPath, JsonConvert.SerializeObject(new { group, ownerId = requestedOwner, actor = actor.ObjectId,
                life = originalLife, activation = originalActivation, requestTick, localAreaIds = oldAreaIds.ToArray() }, Formatting.Indented));
            status = "RUNNING";
            Write("death-requested-area-active-before-pulse", server);
        }
        if (server != null && server.health == 0 && !released)
        { InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = aimPixel }); released = true; Write("release-after-death", server); }
        if (File.Exists(serverResultPath) && server != null && server.life == originalLife + 1 && server.tick >= requestTick + 120 + 60)
        { status = "PASS"; Write("reconciled-after-respawn", server); finish(); return; }
        Write("observe", server);
    }
    catch (Exception error) { status = "INCOMPLETE"; detail = "fixture:" + error.GetType().Name + ":" + error.Message; finish(); }
};
SessionState.SetString(key + "ownerActive", group); EditorApplication.update += update;
reload = () => finish(); AssemblyReloadEvents.beforeAssemblyReload += reload;
playChanged = state => { if (state == PlayModeStateChange.ExitingPlayMode) finish(); }; EditorApplication.playModeStateChanged += playChanged;
return new { group, owner = requestedOwner, role, status, fixtureSha256 = fixtureHash, scope = scope.Id, requestPath, serverResultPath };
