// Live grenade cover and preview/flight check using one normal owner Press.
// The optional host companion must be active for a client-owned case.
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

const string key = "AbilityAcceptance.GrenadeCover.";
const string wallName = "AbilityAcceptance grenade blast cover";
public sealed class GrenadeServerTraceLine
{
    public bool server { get; set; }
    public bool hasContact { get; set; }
    public bool effect { get; set; }
    public uint actor { get; set; }
    public uint activation { get; set; }
    public uint target { get; set; }
    public uint targetLife { get; set; }
    public byte failure { get; set; }
    public byte emission { get; set; }
    public byte pass { get; set; }
    public int damage { get; set; }
    public ulong tick { get; set; }
}
if (!EditorApplication.isPlaying || !CapsuleMotor.Local || NetworkProbeScope.Busy ||
    !string.IsNullOrEmpty(SessionState.GetString(key + "active", "")))
    throw new InvalidOperationException("A connected owned player in Play Mode and an idle probe are required.");
var pawn = CapsuleMotor.Local;
var actor = CombatActor.Actors.Single(a => a && a.Manager == pawn.predictionManager && a.IsPlayer && a.Identity.isOwner);
var reader = pawn.GetComponent<CapsuleInputReader>();
var targetName = NetworkManager.main.isServer ? "Near Target A" : "Near Target B";
var targetObject = GameObject.Find(targetName);
var target = targetObject ? targetObject.GetComponent<CombatActor>() : null;
if (!reader || !target || !Camera.main || Mouse.current == null) throw new InvalidOperationException("Input/camera/target preflight failed.");
var owner = pawn.owner.ToString(); var role = NetworkManager.main.isServer ? "host" : "client";
var project = ParrelSync.ClonesManager.GetOriginalProjectPath();
var group = SessionState.GetString(key + "group", ""); if (string.IsNullOrEmpty(group)) group = Guid.NewGuid().ToString("N");
var root = Path.Combine(project, "TestResults", "GrenadeCover", group); Directory.CreateDirectory(root);
var tracePath = Path.Combine(root, "trace.jsonl"); var resultPath = Path.Combine(root, "result.json");
var serverTracePath = Path.Combine(root, "server-trace.jsonl"); var serverResultPath = Path.Combine(root, "server-result.json");
var fixturePath = Path.Combine(project, "Documentation", "Evidence", "AbilityAcceptanceFixtures-2026-11-11", "GrenadeCoverFixture.cs");
var fixtureHash = BitConverter.ToString(System.Security.Cryptography.SHA256.Create().ComputeHash(File.ReadAllBytes(fixturePath))).Replace("-", "").ToLowerInvariant();
string SourceDigestAt(string rootPath)
{
    var roots = new[] { "Assets", "Scripts", "ProjectSettings", "Packages/dev.purrnet.purrdiction" };
    var files = roots.SelectMany(relative => Directory.GetFiles(Path.Combine(rootPath, relative), "*", SearchOption.AllDirectories))
        .Select(path => Path.GetRelativePath(rootPath, path).Replace('\\', '/'))
        .Concat(new[] { "Packages/manifest.json", "Packages/packages-lock.json" })
        .OrderBy(path => path, StringComparer.Ordinal).ToArray();
    using var sha = System.Security.Cryptography.SHA256.Create(); using var bytes = new MemoryStream();
    using (var writer = new BinaryWriter(bytes, System.Text.Encoding.UTF8, true))
    {
        writer.Write("all-assets+scripts+project-settings+embedded-sdk-v4");
        foreach (var relative in files) { var data = File.ReadAllBytes(Path.Combine(rootPath, relative.Replace('/', Path.DirectorySeparatorChar))); writer.Write(relative); writer.Write(data.Length); writer.Write(data); }
    }
    return BitConverter.ToString(sha.ComputeHash(bytes.ToArray())).Replace("-", "").ToLowerInvariant();
}
var trace = new StreamWriter(new FileStream(tracePath, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
var scope = new NetworkProbeScope("grenade-preview-flight-cover"); scope.IsolateInputDevices();
var baseline = scope.ReadServer(); var pressBaseline = reader.CombatDiagnostics.pressCommands;
var aimPixel = Vector2.zero; var aimPoint = Vector3.zero; var direction = Vector3.zero; var wall = (GameObject)null;
var preview = new List<Vector3>(); var actual = new List<Vector3>(); var actualMinTicks = new HashSet<ulong>();
var startPos = Vector3.zero; var startVelocity = Vector3.zero; var projectileId = ""; var activation = 0u;
var phase = "selecting"; var began = EditorApplication.timeSinceStartup; var phaseAt = began;
var pressed = false; var released = false; var previewShot = false; var complete = false; var status = "INCOMPLETE"; var detail = "waiting-baseline";
var priorFrame = Time.frameCount; Action finish = null; EditorApplication.CallbackFunction update = null;
Action<PlayModeStateChange> playChanged = null; AssemblyReloadEvents.AssemblyReloadCallback reload = null;
var previewImage = Path.Combine(project, "TestResults", "AbilityAcceptance", "grenade-preview-" + role + ".png");
var spec = AbilityDefinitions.Get(AbilityDefinitionId.Grenade);

void BuildAimAndWall()
{
    direction = target.transform.position - pawn.transform.position; direction.y = 0;
    if (direction.sqrMagnitude < .01f) throw new InvalidOperationException("Owner/target direction is degenerate.");
    direction.Normalize(); aimPoint = target.transform.position - direction * 1.6f; aimPoint.y = 0;
    var screen = Camera.main.WorldToScreenPoint(aimPoint);
    if (screen.z <= 0 || screen.x < 0 || screen.x >= Screen.width || screen.y < 0 || screen.y >= Screen.height ||
        LabUiInput.PointerBlocked(new Vector2(screen.x, screen.y))) throw new InvalidOperationException("Grenade landing point is not visible/unblocked.");
    aimPixel = new Vector2(screen.x, screen.y);
    if (!Physics.Raycast(Camera.main.ScreenPointToRay(aimPixel), out var ground, 200, ControllerContract.WorldMask, QueryTriggerInteraction.Ignore) ||
        Vector3.Distance(ground.point, aimPoint) > .15f || !AbilitySimulation.ValidPlacement(pawn.transform.position, ground.point, spec.spec.range))
        throw new InvalidOperationException("The aimed floor point is not a valid placement before cover.");
    aimPoint = ground.point;
    var wallCenter = target.transform.position - direction * .8f; wall = new GameObject(wallName);
    wall.transform.position = new Vector3(wallCenter.x, 1, wallCenter.z); wall.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
    wall.AddComponent<BoxCollider>().size = new Vector3(4, 2, .15f); Physics.SyncTransforms();
    if (!AbilitySimulation.ValidPlacement(pawn.transform.position, aimPoint, spec.spec.range) ||
        CombatQueries.Visible(aimPoint, target, out var failure) || failure != CombatFailure.None)
        throw new InvalidOperationException("Cover preflight failed: landing must be valid while target is occluded.");
    var origin = pawn.transform.position + Vector3.up;
    var offset = aimPoint - pawn.transform.position;
    if (offset.magnitude > spec.spec.range) aimPoint = pawn.transform.position + offset.normalized * spec.spec.range;
    var velocity = CombatProjectile.BallisticVelocity(origin, aimPoint, spec.ProjectileLifetime / 60f);
    var previous = origin; float travelled = 0;
    for (int i = 1; i <= spec.ProjectileLifetime; i++)
    {
        var next = CombatProjectile.BallisticPosition(origin, velocity, i / 60f); var segment = next - previous;
        float length = Mathf.Min(segment.magnitude, spec.TravelLimit - travelled);
        next = previous + segment.normalized * length;
        bool blocked = Physics.SphereCast(previous, spec.spec.radius, segment.normalized, out var hit, length, ControllerContract.WorldMask, QueryTriggerInteraction.Ignore);
        if (blocked) next = previous + segment.normalized * hit.distance;
        preview.Add(next); travelled += Vector3.Distance(previous, next); previous = next;
        if (blocked || travelled >= spec.TravelLimit) break;
    }
}
void CollectProjectile(NetworkProbeScope.ServerSample server)
{
    foreach (var shot in CombatProjectile.Instances.Where(p => p && p.Snapshot.initialized && p.Snapshot.source.id == actor.ObjectId && p.Snapshot.definition == AbilityDefinitionId.Grenade))
    {
        var d = shot.Snapshot; if (activation != 0 && d.activation != activation) continue;
        if (activation == 0) activation = d.activation;
        if (startPos == Vector3.zero) { startPos = shot.transform.position; startVelocity = d.velocity; projectileId = shot.id.objectId.ToString(); }
        var sample = shot.transform.position; actual.Add(sample); actualMinTicks.Add(d.lastStepTick);
        trace.WriteLine(JsonConvert.SerializeObject(new { utc = DateTime.UtcNow.ToString("O"), stage = "flight", tick = d.lastStepTick,
            projectile = shot.id.objectId, activation = d.activation, left = d.left, travelled = d.travelled,
            position = new { x = sample.x, y = sample.y, z = sample.z },
            velocity = new { x = d.velocity.x, y = d.velocity.y, z = d.velocity.z }, serverTick = server?.tick ?? 0 }));
    }
}
void Sample(NetworkProbeScope.ServerSample server, string stage)
{
    var hitEvents = Enumerable.Range(0, CombatTraceHub.Count).Select(i => CombatTraceHub.Newest(i))
        .Where(r => r.server && r.actor == actor.ObjectId && r.definition == AbilityDefinitionId.Grenade && r.activation == activation && r.target == target.ObjectId && r.failure == CombatFailure.Placement && r.hasContact).ToArray();
    var targetSample = server?.targets?.FirstOrDefault(t => t.id == target.ObjectId);
    trace.WriteLine(JsonConvert.SerializeObject(new { utc = DateTime.UtcNow.ToString("O"), stage, group, owner, role,
        tick = server?.tick ?? 0, phase = server?.phase.ToString(), casts = server?.casts ?? 0, pulses = server?.pulses ?? 0,
        targetLife = targetSample?.life ?? 0, targetReceived = targetSample?.received ?? 0,
        targetHealth = targetSample?.health ?? 0, activeProjectiles = CombatProjectile.Instances.Count(p => p && p.Snapshot.initialized && p.Snapshot.source.id == actor.ObjectId && p.Snapshot.definition == AbilityDefinitionId.Grenade),
        previewPoints = preview.Count, actualSamples = actual.Count, serverBlockedTargetContacts = hitEvents.Length,
        aim = new { x = aimPoint.x, y = aimPoint.y, z = aimPoint.z }, screen = new { x = aimPixel.x, y = aimPixel.y } }));
}
finish = () => {
    if (complete) return; complete = true;
    try
    {
        EditorApplication.update -= update; AssemblyReloadEvents.beforeAssemblyReload -= reload; EditorApplication.playModeStateChanged -= playChanged;
        if (Mouse.current != null) InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = aimPixel });
        if (wall) UnityEngine.Object.Destroy(wall); Physics.SyncTransforms();
        var server = scope.ReadServer(); Sample(server, "end"); trace.Dispose();
        string digest = "unavailable"; try { digest = SourceDigestAt(project); } catch (Exception error) { detail += ";digest:" + error.GetType().Name; }
        try { scope.Finish(status + " " + detail); } catch (Exception error) { status = "INCOMPLETE"; detail += ";scope:" + error.GetType().Name; }
        float maxDeviation = 0;
        foreach (var point in actual) { float nearest = preview.Count == 0 ? float.PositiveInfinity : preview.Min(p => Vector3.Distance(point, p)); maxDeviation = Mathf.Max(maxDeviation, nearest); }
        var targetSample = server?.targets?.FirstOrDefault(t => t.id == target.ObjectId);
        uint damage = targetSample != null && baseline != null ? targetSample.received - (baseline.targets?.FirstOrDefault(t => t.id == target.ObjectId)?.received ?? 0) : uint.MaxValue;
        bool blockedEvent = false; int serverEffects = 0; int serverTargetContacts = 0;
        if (NetworkManager.main.isServer)
        {
            var records = Enumerable.Range(0, CombatTraceHub.Count).Select(i => CombatTraceHub.Newest(i))
                .Where(r => r.server && r.actor == actor.ObjectId && r.definition == AbilityDefinitionId.Grenade && r.activation == activation && r.target == target.ObjectId).ToArray();
            blockedEvent = records.Any(r => r.failure == CombatFailure.Placement && r.hasContact);
            serverEffects = records.Count(r => r.effect); serverTargetContacts = records.Count(r => r.hasContact);
        }
        else if (File.Exists(serverTracePath))
        {
            var records = File.ReadAllLines(serverTracePath).Where(line => !string.IsNullOrWhiteSpace(line))
                .Select(line => JsonConvert.DeserializeObject<GrenadeServerTraceLine>(line)).ToArray();
            blockedEvent = records.Any(r => r.server && r.actor == actor.ObjectId && r.activation == activation && r.target == target.ObjectId && r.failure == (byte)CombatFailure.Placement && r.hasContact);
            serverEffects = records.Count(r => r.server && r.actor == actor.ObjectId && r.activation == activation && r.target == target.ObjectId && r.effect);
            serverTargetContacts = records.Count(r => r.server && r.actor == actor.ObjectId && r.activation == activation && r.target == target.ObjectId && r.hasContact);
        }
        bool pathPass = actual.Count >= 3 && preview.Count >= 3 && maxDeviation <= spec.spec.radius;
        bool coverPass = server != null && server.casts == baseline.casts + 1 && damage == 0 && blockedEvent && serverEffects == 0 && serverTargetContacts > 0 &&
            !CombatProjectile.Instances.Any(p => p && p.Snapshot.initialized && p.Snapshot.source.id == actor.ObjectId && p.Snapshot.definition == AbilityDefinitionId.Grenade);
        bool imageExists = File.Exists(previewImage);
        if (status != "INCOMPLETE") { status = pathPass && coverPass && imageExists ? "PASS" : "FAIL";
            detail = "flightSamples=" + actual.Count + ";previewPoints=" + preview.Count + ";maxDeviation=" + maxDeviation.ToString("F4") + ";radius=" + spec.spec.radius + ";damage=" + damage + ";serverBlockedContact=" + blockedEvent + ";serverTargetContacts=" + serverTargetContacts + ";serverEffects=" + serverEffects + ";previewImage=" + imageExists + ";targetLife=" + (targetSample?.life ?? 0); }
        File.WriteAllText(resultPath, JsonConvert.SerializeObject(new { group, owner, role, status, detail, activation, projectileId,
            target = target.name, aim = new { x = aimPoint.x, y = aimPoint.y, z = aimPoint.z }, sourceDigest = digest,
            fixturePath = "Documentation/Evidence/AbilityAcceptanceFixtures-2026-11-11/GrenadeCoverFixture.cs", fixtureSha256 = fixtureHash,
            previewImage, trace = tracePath, serverTrace = serverTracePath, completedUtc = DateTime.UtcNow.ToString("O") }, Formatting.Indented));
    }
    finally { SessionState.EraseString(key + "active"); }
};
update = () => {
    try
    {
        if (!EditorApplication.isPlaying || !pawn || !actor || !target || !NetworkManager.main || !string.Equals(pawn.owner.ToString(), owner, StringComparison.Ordinal))
        { status = "INCOMPLETE"; detail = "session-owner-ended"; finish(); return; }
        if (Time.frameCount == priorFrame) return; priorFrame = Time.frameCount;
        if (EditorApplication.timeSinceStartup - began > 12) { status = "INCOMPLETE"; detail = "timeout"; finish(); return; }
        if (!Application.isFocused) { status = "INCOMPLETE"; detail = "focus-lost"; finish(); return; }
        var server = scope.ReadServer(); if (baseline == null && server != null) baseline = server;
        if (baseline == null) return;
        if (!pressed && !previewShot)
        {
            InputSystem.QueueStateEvent(Mouse.current, new MouseState());
            if (server.phase != CastPhase.Ready || server.equippedDefinition != AbilityDefinitionId.Grenade)
            { reader.RequestDefinition(AbilityDefinitionId.Grenade); return; }
            BuildAimAndWall(); InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = aimPixel });
            ScreenCapture.CaptureScreenshot(previewImage); previewShot = true; phaseAt = EditorApplication.timeSinceStartup; phase = "preview"; return;
        }
        if (previewShot && !pressed && EditorApplication.timeSinceStartup - phaseAt >= .12)
        {
            var mouse = new MouseState { position = aimPixel }.WithButton(MouseButton.Left); InputSystem.QueueStateEvent(Mouse.current, mouse);
            pressed = true; phaseAt = EditorApplication.timeSinceStartup; phase = "pressed"; Sample(server, phase); return;
        }
        if (pressed && !released && EditorApplication.timeSinceStartup - phaseAt >= .16)
        { InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = aimPixel }); released = true; phase = "released"; }
        server = scope.ReadServer(); CollectProjectile(server); Sample(server, phase);
        bool serverTraceReady = NetworkManager.main.isServer || File.Exists(serverResultPath);
        if (released && server != null && server.casts == baseline.casts + 1 && actual.Count >= 3 && serverTraceReady &&
            !CombatProjectile.Instances.Any(p => p && p.Snapshot.initialized && p.Snapshot.source.id == actor.ObjectId && p.Snapshot.definition == AbilityDefinitionId.Grenade) &&
            EditorApplication.timeSinceStartup - phaseAt > .65) { status = "PASS"; finish(); }
        else if (released && EditorApplication.timeSinceStartup - phaseAt > 4) { status = "INCOMPLETE"; detail = "no-complete-flight-or-authoritative-cast"; finish(); }
    }
    catch (Exception error) { status = "INCOMPLETE"; detail = "fixture:" + error.GetType().Name + ":" + error.Message; finish(); }
};
SessionState.SetString(key + "active", group); EditorApplication.update += update;
reload = () => finish(); AssemblyReloadEvents.beforeAssemblyReload += reload;
playChanged = state => { if (state == PlayModeStateChange.ExitingPlayMode) finish(); }; EditorApplication.playModeStateChanged += playChanged;
return new { group, owner, role, status, fixtureSha256 = fixtureHash, scope = scope.Id };
