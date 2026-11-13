// Live negative placement check for one owned player. Uses ordinary owner input;
// the only temporary scene mutation is a removable low world collider for the
// occlusion case. Nothing is saved or imported into Assets.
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

const string key = "AbilityAcceptance.BlizzardSpatial.";
if (!EditorApplication.isPlaying || !CapsuleMotor.Local || NetworkProbeScope.Busy ||
    !string.IsNullOrEmpty(SessionState.GetString(key + "active", "")))
    throw new InvalidOperationException("A connected owned player in Play Mode and an idle probe are required.");
var caseName = SessionState.GetString(key + "case", "");
if (caseName != "out-of-range" && caseName != "no-ground" && caseName != "occluded")
    throw new InvalidOperationException("Set case to out-of-range, no-ground, or occluded before running.");

var pawn = CapsuleMotor.Local;
var actor = CombatActor.Actors.Single(a => a && a.Manager == pawn.predictionManager && a.IsPlayer && a.Identity.isOwner);
var reader = pawn.GetComponent<CapsuleInputReader>();
if (!reader || Camera.main == null || Mouse.current == null) throw new InvalidOperationException("Input/camera preflight failed.");
var owner = pawn.owner.ToString();
var role = NetworkManager.main.isServer ? "host" : "client";
var targetName = NetworkManager.main.isServer ? "Near Target A" : "Near Target B";
var targetObject = GameObject.Find(targetName);
if (!targetObject) throw new InvalidOperationException("Role target missing: " + targetName);
var group = Guid.NewGuid().ToString("N");
var project = ParrelSync.ClonesManager.GetOriginalProjectPath();
var root = Path.Combine(project, "TestResults", "BlizzardSpatial", group);
Directory.CreateDirectory(root);
var tracePath = Path.Combine(root, "trace.jsonl");
var resultPath = Path.Combine(root, "result.json");
var fixturePath = Path.Combine(project, "Documentation", "Evidence", "AbilityAcceptanceFixtures-2026-11-11", "BlizzardSpatialFixture.cs");
var fixtureHash = BitConverter.ToString(System.Security.Cryptography.SHA256.Create().ComputeHash(File.ReadAllBytes(fixturePath))).Replace("-", "").ToLowerInvariant();
string SourceDigestAt(string rootPath)
{
    var roots = new[] { "Assets", "Scripts", "ProjectSettings", "Packages/dev.purrnet.purrdiction" };
    var files = roots.SelectMany(relative => Directory.GetFiles(Path.Combine(rootPath, relative), "*", SearchOption.AllDirectories))
        .Select(path => Path.GetRelativePath(rootPath, path).Replace('\\', '/'))
        .Concat(new[] { "Packages/manifest.json", "Packages/packages-lock.json" })
        .OrderBy(path => path, StringComparer.Ordinal).ToArray();
    using var sha = System.Security.Cryptography.SHA256.Create();
    using var bytes = new MemoryStream();
    using (var writer = new BinaryWriter(bytes, System.Text.Encoding.UTF8, true))
    {
        writer.Write("all-assets+scripts+project-settings+embedded-sdk-v4");
        foreach (var relative in files)
        {
            var content = File.ReadAllBytes(Path.Combine(rootPath, relative.Replace('/', Path.DirectorySeparatorChar)));
            writer.Write(relative); writer.Write(content.Length); writer.Write(content);
        }
    }
    return BitConverter.ToString(sha.ComputeHash(bytes.ToArray())).Replace("-", "").ToLowerInvariant();
}
var trace = new StreamWriter(new FileStream(tracePath, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
var scope = new NetworkProbeScope("blizzard-spatial-" + caseName);
scope.IsolateInputDevices();
var baseline = scope.Baseline;
if (baseline == null) baseline = scope.ReadServer();
var pressBaseline = reader.CombatDiagnostics.pressCommands;
var aimPixel = Vector2.zero;
var intendedPoint = Vector3.zero;
var wall = (GameObject)null;
var began = EditorApplication.timeSinceStartup;
var pressed = false;
var released = false;
var ended = false;
var status = "INCOMPLETE";
var detail = "preflight";
var previousFrame = Time.frameCount;
Action finish = null;
EditorApplication.CallbackFunction update = null;
Action<PlayModeStateChange> playChanged = null;
AssemblyReloadEvents.AssemblyReloadCallback reload = null;

bool WorldPoint(Vector2 pixel, out RaycastHit hit)
    => Physics.Raycast(Camera.main.ScreenPointToRay(pixel), out hit, 200, ControllerContract.WorldMask, QueryTriggerInteraction.Ignore);
bool Visible(Vector3 point)
{
    var delta = point - (pawn.transform.position + Vector3.up);
    return !Physics.Raycast(pawn.transform.position + Vector3.up, delta.normalized, delta.magnitude, ControllerContract.WorldMask, QueryTriggerInteraction.Ignore);
}
void FindPoint()
{
    var candidates = new List<(Vector2 pixel, Vector3 point, float distance)>();
    int step = Mathf.Max(16, Mathf.Min(Screen.width, Screen.height) / 24);
    for (int y = step; y < Screen.height; y += step)
    for (int x = step; x < Screen.width; x += step)
    {
        var pixel = new Vector2(x, y);
        if (!WorldPoint(pixel, out var hit) || hit.normal.y < Mathf.Cos(ControllerContract.SlopeLimit * Mathf.Deg2Rad)) continue;
        float distance = Vector3.Distance(pawn.transform.position, hit.point);
        candidates.Add((pixel, hit.point, distance));
    }
    if (caseName == "no-ground")
    {
        for (int y = step; y < Screen.height; y += step)
        for (int x = step; x < Screen.width; x += step)
        {
            var pixel = new Vector2(x, y);
            if (!WorldPoint(pixel, out _)) { aimPixel = pixel; intendedPoint = default; return; }
        }
        throw new InvalidOperationException("No screen ray without ground was available; no input sent.");
    }
    if (caseName == "out-of-range")
    {
        var candidate = candidates.Where(c => c.distance > AbilityDefinitions.Get(AbilityDefinitionId.SustainedBlizzard).spec.range && Visible(c.point))
            .OrderByDescending(c => c.distance).FirstOrDefault();
        if (candidate.distance <= AbilityDefinitions.Get(AbilityDefinitionId.SustainedBlizzard).spec.range)
            throw new InvalidOperationException("No visible grounded point outside configured range; no input sent.");
        aimPixel = candidate.pixel; intendedPoint = candidate.point; return;
    }
    if (caseName == "occluded")
    {
        var requested = new Vector3(-14.1327477f, 0, -4.859909f);
        var pixel = Camera.main.WorldToScreenPoint(requested);
        if (pixel.z <= 0 || pixel.x < 0 || pixel.x >= Screen.width || pixel.y < 0 || pixel.y >= Screen.height ||
            !WorldPoint(pixel, out var floorHit) || Vector3.Distance(floorHit.point, requested) > .1f ||
            !AbilitySimulation.ValidPlacement(pawn.transform.position, floorHit.point,
                AbilityDefinitions.Get(AbilityDefinitionId.SustainedBlizzard).spec.range))
            throw new InvalidOperationException("Recorded server/client aim point is no longer a visible valid floor point; no input sent.");
        var rayDelta = floorHit.point - (pawn.transform.position + Vector3.up);
        var rayBlocker = pawn.transform.position + Vector3.up + rayDelta * .15f;
        wall = new GameObject("AbilityAcceptance temporary occlusion wall");
        wall.transform.position = new Vector3(rayBlocker.x, .8f, rayBlocker.z);
        wall.transform.rotation = Quaternion.LookRotation(new Vector3(rayDelta.x, 0, rayDelta.z), Vector3.up);
        wall.AddComponent<BoxCollider>().size = new Vector3(4, 1.2f, .15f); Physics.SyncTransforms();
        bool visible = WorldPoint(pixel, out var actualHit) && Vector3.Distance(actualHit.point, floorHit.point) < .1f;
        bool blocked = !AbilitySimulation.ValidPlacement(pawn.transform.position, floorHit.point,
            AbilityDefinitions.Get(AbilityDefinitionId.SustainedBlizzard).spec.range);
        if (!visible || !blocked) throw new InvalidOperationException("Recorded occlusion geometry did not meet cursor-visible/caster-blocked preflight; no input sent.");
        aimPixel = new Vector2(pixel.x, pixel.y); intendedPoint = floorHit.point; return;
    }
    var valid = candidates.Where(c => AbilitySimulation.ValidPlacement(pawn.transform.position, c.point,
        AbilityDefinitions.Get(AbilityDefinitionId.SustainedBlizzard).spec.range)).OrderByDescending(c => c.distance).ToArray();
    foreach (var candidate in valid)
    {
        var delta = candidate.point - (pawn.transform.position + Vector3.up);
        // Block the low caster-to-ground ray close to the pawn while staying
        // below the downward camera ray that must still select the floor.
        var midpoint = pawn.transform.position + Vector3.up + delta * .15f;
        wall = new GameObject("AbilityAcceptance temporary occlusion wall");
        wall.transform.position = new Vector3(midpoint.x, .8f, midpoint.z);
        wall.transform.rotation = Quaternion.LookRotation(new Vector3(delta.x, 0, delta.z), Vector3.up);
        var box = wall.AddComponent<BoxCollider>(); box.size = new Vector3(4, 1.2f, .15f);
        Physics.SyncTransforms();
        bool cameraStillSeesPoint = WorldPoint(candidate.pixel, out var cameraHit) && Vector3.Distance(cameraHit.point, candidate.point) < .1f;
        bool serverPathBlocked = !AbilitySimulation.ValidPlacement(pawn.transform.position, candidate.point,
            AbilityDefinitions.Get(AbilityDefinitionId.SustainedBlizzard).spec.range);
        if (cameraStillSeesPoint && serverPathBlocked)
        { aimPixel = candidate.pixel; intendedPoint = candidate.point; return; }
        UnityEngine.Object.Destroy(wall); wall = null; Physics.SyncTransforms();
    }
    throw new InvalidOperationException("Could not construct a cursor-visible but caster-occluded placement; no input sent.");
}

void Sample(NetworkProbeScope.ServerSample server, string stage)
{
    int areas = CombatArea.Instances.Count(a => a && a.Snapshot.initialized && a.Snapshot.source.id == actor.ObjectId);
    trace.WriteLine(JsonConvert.SerializeObject(new {
        utc = DateTime.UtcNow.ToString("O"), caseName, stage, group, owner, role,
        frame = Time.frameCount, serverFresh = server != null, tick = server?.tick ?? 0,
        equipped = server?.equippedDefinition.ToString(), phase = server?.phase.ToString(),
        casts = server?.casts ?? 0, rejections = server?.rejections ?? 0,
        failure = server?.lastFailure.ToString(), pulses = server?.pulses ?? 0,
        targetDamage = server?.damageDealt ?? 0, localPresses = reader.CombatDiagnostics.pressCommands - pressBaseline,
        areas, aimPixel = new { x = aimPixel.x, y = aimPixel.y },
        intendedPoint = new { x = intendedPoint.x, y = intendedPoint.y, z = intendedPoint.z }
    }));
}
finish = () => {
    if (ended) return; ended = true;
    try {
        EditorApplication.update -= update; AssemblyReloadEvents.beforeAssemblyReload -= reload;
        EditorApplication.playModeStateChanged -= playChanged;
        if (Mouse.current != null) InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = aimPixel });
        if (wall) UnityEngine.Object.Destroy(wall);
        Physics.SyncTransforms();
        var server = scope.ReadServer(); Sample(server, "end"); trace.Dispose();
        string digest = "unavailable";
        try { digest = SourceDigestAt(project); } catch (Exception error) { detail += ";digest:" + error.GetType().Name; }
        try { scope.Finish(status + " " + detail); } catch (Exception error) { status = "INCOMPLETE"; detail += ";scope:" + error.GetType().Name; }
        try
        {
            File.WriteAllText(resultPath, JsonConvert.SerializeObject(new {
                group, owner, role, caseName, status, detail, sourceDigest = digest,
                fixturePath = "Documentation/Evidence/AbilityAcceptanceFixtures-2026-11-11/BlizzardSpatialFixture.cs",
                fixtureSha256 = fixtureHash, trace = tracePath, completedUtc = DateTime.UtcNow.ToString("O")
            }, Formatting.Indented));
        }
        catch (Exception error)
        {
            try { File.AppendAllText(tracePath, JsonConvert.SerializeObject(new { utc = DateTime.UtcNow.ToString("O"), stage = "receipt-write-failure", type = error.GetType().Name, error.Message }) + Environment.NewLine); }
            catch { }
        }
    } finally { SessionState.EraseString(key + "active"); }
};
update = () => {
    try {
        if (!EditorApplication.isPlaying || !pawn || !actor || !NetworkManager.main || !string.Equals(pawn.owner.ToString(), owner, StringComparison.Ordinal))
        { status = "INCOMPLETE"; detail = "session-owner-ended"; finish(); return; }
        if (Time.frameCount == previousFrame) return; previousFrame = Time.frameCount;
        if (EditorApplication.timeSinceStartup - began > 12) { status = "INCOMPLETE"; detail = "timeout"; finish(); return; }
        if (!Application.isFocused) { status = "INCOMPLETE"; detail = "focus-lost"; finish(); return; }
        var server = scope.ReadServer();
        if (baseline == null && server != null) baseline = server;
        if (baseline == null) { Sample(server, "waiting-baseline"); return; }
        if (!pressed)
        {
            if (server == null || server.phase != CastPhase.Ready || server.equippedDefinition != AbilityDefinitionId.SustainedBlizzard)
            {
                InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = new Vector2(Screen.width * .5f, Screen.height * .5f) });
                reader.RequestDefinition(AbilityDefinitionId.SustainedBlizzard);
                Sample(server, "selecting"); return;
            }
            if (aimPixel == Vector2.zero) FindPoint();
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = aimPixel }.WithButton(MouseButton.Left));
            pressed = true; began = EditorApplication.timeSinceStartup; Sample(server, "press-sent"); return;
        }
        if (!released && EditorApplication.timeSinceStartup - began >= .2)
        {
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = aimPixel }); released = true; began = EditorApplication.timeSinceStartup;
        }
        server = scope.ReadServer(); Sample(server, released ? "observing" : "held");
        if (released && server != null && server.rejections > baseline.rejections)
        {
            var expected = caseName == "no-ground" ? CombatFailure.Aim : CombatFailure.Placement;
            bool pass = server.casts == baseline.casts && server.rejections == baseline.rejections + 1 &&
                server.lastFailure == expected && server.pulses == baseline.pulses &&
            server.damageDealt == baseline.damageDealt && CombatArea.Instances.All(a => !a || !a.Snapshot.initialized || a.Snapshot.source.id != actor.ObjectId);
            status = pass ? "PASS" : "FAIL";
            detail = "expectedFailure=" + expected + ";actual=" + server.lastFailure + ";casts=" + server.casts + ";rejections=" + server.rejections + ";areas=" + CombatArea.Instances.Count(a => a && a.Snapshot.initialized && a.Snapshot.source.id == actor.ObjectId);
            finish(); return;
        }
        if (released && EditorApplication.timeSinceStartup - began > 1.5)
        { status = "FAIL"; detail = "no-authoritative-placement-rejection"; finish(); }
    }
    catch (Exception error) { status = "INCOMPLETE"; detail = "fixture:" + error.GetType().Name + ":" + error.Message; finish(); }
};
SessionState.SetString(key + "active", group);
EditorApplication.update += update;
reload = () => finish(); AssemblyReloadEvents.beforeAssemblyReload += reload;
playChanged = state => { if (state == PlayModeStateChange.ExitingPlayMode) finish(); };
EditorApplication.playModeStateChanged += playChanged;
return new { group, owner, role, caseName, status, fixtureSha256 = fixtureHash, scope = scope.Id };
