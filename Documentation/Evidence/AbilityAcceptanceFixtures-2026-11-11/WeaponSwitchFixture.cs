// One owned-player acceptance case: switch away from an active ChargedSlash.
// The fixture uses the ordinary CapsuleInputReader selection path and synthetic
// isolated devices; it never writes predicted/authoritative combat state.
using System;
using System.IO;
using System.Linq;
using CapsuleGame;
using CapsuleGame.Combat;
using PurrNet;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Newtonsoft.Json;

const string key = "AbilityAcceptance.WeaponSwitch.";
if (!EditorApplication.isPlaying || !CapsuleMotor.Local || NetworkProbeScope.Busy ||
    !string.IsNullOrEmpty(SessionState.GetString(key + "active", "")))
    throw new InvalidOperationException("A connected owned player in Play Mode and an idle probe are required.");

var pawn = CapsuleMotor.Local;
var actor = CombatActor.Actors.Single(a => a && a.Manager == pawn.predictionManager && a.IsPlayer && a.Identity.isOwner);
var reader = pawn.GetComponent<CapsuleInputReader>();
var target = GameObject.Find(NetworkManager.main.isServer ? "Near Target A" : "Near Target B");
if (!reader || !target) throw new InvalidOperationException("Owned input reader or role-specific target is missing.");

var group = Guid.NewGuid().ToString("N");
var project = ParrelSync.ClonesManager.GetOriginalProjectPath();
var root = Path.Combine(project, "TestResults", "WeaponSwitch", group);
Directory.CreateDirectory(root);
var tracePath = Path.Combine(root, "trace.jsonl");
var resultPath = Path.Combine(root, "result.json");
var fixturePath = Path.Combine(project, "Documentation", "Evidence", "AbilityAcceptanceFixtures-2026-11-11", "WeaponSwitchFixture.cs");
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
var scope = new NetworkProbeScope("weapon-switch-charged-slash");
scope.IsolateInputDevices();
NetworkProbeScope.ServerSample baseline = null;

var owner = pawn.owner.ToString();
var role = NetworkManager.main.isServer ? "host" : "client";
var pressBaseline = reader.CombatDiagnostics.pressCommands;
var aim = Camera.main.WorldToScreenPoint(target.transform.position + Vector3.up);
var began = EditorApplication.timeSinceStartup;
var chargeStart = 0UL;
var switchTick = 0UL;
var switchRequested = false;
var switched = false;
var inputReleased = false;
var failed = false;
var status = "INCOMPLETE";
var detail = "waiting-for-authoritative-charge";
var previousFrame = Time.frameCount;
Action finish = null;
EditorApplication.CallbackFunction update = null;
Action<PlayModeStateChange> playChanged = null;
AssemblyReloadEvents.AssemblyReloadCallback reload = null;

void WriteSample(NetworkProbeScope.ServerSample server, bool held, string stage)
{
    var serverTarget = server?.targets?.FirstOrDefault(t => t.name == target.name);
    trace.WriteLine(JsonConvert.SerializeObject(new {
        utc = DateTime.UtcNow.ToString("O"), stage, owner, role,
        localFrame = Time.frameCount, serverFresh = server != null,
        localDefinition = pawn.Snapshot.combat.equippedDefinition.ToString(),
        localPhase = pawn.Snapshot.combat.phase.ToString(),
        localActivation = pawn.Snapshot.combat.activations,
        localDamage = pawn.Snapshot.combat.damageDealt,
        localPresses = reader.CombatDiagnostics.pressCommands - pressBaseline,
        held, serverTick = server?.tick ?? 0,
        serverDefinition = server?.equippedDefinition.ToString(),
        serverPhase = server?.phase.ToString(), serverCasts = server?.casts ?? 0,
        serverDamage = server?.damageDealt ?? 0,
        target = serverTarget == null ? null : new { serverTarget.name, serverTarget.id, serverTarget.life,
            serverTarget.received, serverTarget.health, serverTarget.shield,
            position = new { x = serverTarget.position.x, y = serverTarget.position.y, z = serverTarget.position.z } }
    }));
}

finish = () => {
    if (failed) return;
    failed = true;
    try {
        EditorApplication.update -= update;
        AssemblyReloadEvents.beforeAssemblyReload -= reload;
        EditorApplication.playModeStateChanged -= playChanged;
        if (Mouse.current != null) InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = aim });
        trace.WriteLine(JsonConvert.SerializeObject(new { utc = DateTime.UtcNow.ToString("O"), stage = "end", group, owner, role,
            status, detail, chargeStart, switchTick, serverFresh = scope.ReadServer() != null }));
        trace.Dispose();
        try { scope.Finish(status + " " + detail); }
        catch (Exception error) { status = "INCOMPLETE"; detail += ";scope-cleanup:" + error.GetType().Name; }
        File.WriteAllText(resultPath, JsonConvert.SerializeObject(new {
            group, owner, role, status, detail, chargeStart, switchTick,
            sourceDigest = SourceDigestAt(project), fixturePath = "Documentation/Evidence/AbilityAcceptanceFixtures-2026-11-11/WeaponSwitchFixture.cs",
            fixtureSha256 = fixtureHash, trace = tracePath, completedUtc = DateTime.UtcNow.ToString("O")
        }, Formatting.Indented));
    } finally { SessionState.EraseString(key + "active"); }
};

update = () => {
    try {
        if (!EditorApplication.isPlaying || !pawn || !actor || !NetworkManager.main ||
            !string.Equals(pawn.owner.ToString(), owner, StringComparison.Ordinal))
        { status = "INCOMPLETE"; detail = "session-or-owner-ended"; finish(); return; }
        if (Time.frameCount == previousFrame) return;
        previousFrame = Time.frameCount;
        if (EditorApplication.timeSinceStartup - began > 12)
        { status = "INCOMPLETE"; detail = "acceptance-timeout"; finish(); return; }
        if (SessionState.GetBool(key + "cancel", false))
        { status = "INCOMPLETE"; detail = "cancelled"; finish(); return; }
        if (!Application.isFocused)
        { status = "INCOMPLETE"; detail = "focus-lost"; finish(); return; }

        var server = scope.ReadServer();
        var state = pawn.Snapshot.combat;
        if (server == null) { WriteSample(null, false, "waiting-server"); return; }
        if (baseline == null) { baseline = server; WriteSample(server, false, "baseline"); return; }
        var point = Camera.main.WorldToScreenPoint(target.transform.position + Vector3.up);
        if (point.z <= 0 || point.x < 0 || point.x >= Screen.width || point.y < 0 || point.y >= Screen.height ||
            LabUiInput.PointerBlocked(new Vector2(point.x, point.y)))
        { status = "INCOMPLETE"; detail = "aim-not-visible-or-ui-blocked"; WriteSample(server, false, "preflight-failed"); finish(); return; }
        aim = point;

        bool held = false;
        if (!switchRequested && server.phase == CastPhase.Ready && server.casts == baseline.casts &&
            server.equippedDefinition != AbilityDefinitionId.ChargedSlash)
            reader.RequestDefinition(AbilityDefinitionId.ChargedSlash);
        if (!switchRequested && server.phase == CastPhase.Ready && server.equippedDefinition == AbilityDefinitionId.ChargedSlash)
        {
            held = !inputReleased;
            if (!inputReleased) {
                var mouse = new MouseState { position = point }.WithButton(MouseButton.Left);
                InputSystem.QueueStateEvent(Mouse.current, mouse);
                if (reader.CombatDiagnostics.pressCommands > pressBaseline && server.phase == CastPhase.Ready && server.casts == baseline.casts)
                    detail = "press-captured-awaiting-authoritative-charge";
            }
        }
        if (!switchRequested && server.phase == CastPhase.Charging && server.equippedDefinition == AbilityDefinitionId.ChargedSlash)
        {
            if (chargeStart == 0) chargeStart = server.castStartTick;
            held = !inputReleased;
            if (server.tick >= chargeStart + 18)
            {
                reader.RequestDefinition(AbilityDefinitionId.Slash);
                switchTick = server.tick;
                switchRequested = true;
                inputReleased = true;
                held = false;
                detail = "selection-change-requested-during-charge";
            }
            else InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = point }.WithButton(MouseButton.Left));
        }
        else if (switchRequested) {
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = point });
            held = false;
            if (!switched && server.equippedDefinition == AbilityDefinitionId.Slash && server.phase != CastPhase.Charging)
                switched = true;
            if (switched && server.tick >= switchTick + 30)
            {
                var serverTarget = server.targets?.FirstOrDefault(t => t.name == target.name);
                uint targetDamage = serverTarget != null ? serverTarget.received -
                    (baseline.targets?.FirstOrDefault(t => t.name == target.name)?.received ?? 0) : uint.MaxValue;
                bool noResidual = server.casts == baseline.casts + 1 && targetDamage == 0 &&
                    server.equippedDefinition == AbilityDefinitionId.Slash && server.phase == CastPhase.Ready &&
                    server.lastFailure == CombatFailure.Cancelled;
                status = noResidual ? "PASS" : "FAIL";
                detail = "switchAck=" + switched + ";casts=" + server.casts + ";targetDamage=" + targetDamage +
                    ";phase=" + server.phase + ";equipped=" + server.equippedDefinition;
                WriteSample(server, false, "verdict"); finish(); return;
            }
        }
        WriteSample(server, held, switchRequested ? "switch-pending" : server.phase.ToString());
    }
    catch (Exception error) { status = "INCOMPLETE"; detail = "fixture-error:" + error.GetType().Name + ":" + error.Message; finish(); }
};

SessionState.SetString(key + "active", group);
SessionState.SetBool(key + "cancel", false);
EditorApplication.update += update;
reload = () => finish();
AssemblyReloadEvents.beforeAssemblyReload += reload;
playChanged = state => { if (state == PlayModeStateChange.ExitingPlayMode) finish(); };
EditorApplication.playModeStateChanged += playChanged;
return new { group, owner, role, status, root, baselineCasts = baseline != null ? baseline.casts : 0,
    fixtureSha256 = fixtureHash, scope = scope.Id };
