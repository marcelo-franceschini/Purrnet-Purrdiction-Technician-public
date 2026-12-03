using System;
using System.IO;
using System.Linq;
using CapsuleGame;
using CapsuleGame.Combat;
using UnityEditor;
using UnityEngine;

// Read-only, bounded Editor observation for short acceptance cases. This is not
// a tick journal or performance measurement and never produces a PASS verdict.
public static class AbilityAcceptanceEvidence
{
    [Serializable] sealed class Header
    {
        public string kind = "header", utc, project, label, sourceDigest, configuration, content;
        public int protocol;
        public bool clone;
    }
    [Serializable] sealed class Actor
    {
        public string name, owner;
        public uint id;
        public bool server, owned;
        public ulong tick;
        public Vector3 position;
        public CombatState state;
    }
    [Serializable] sealed class Shot
    {
        public uint id, activation, pulse;
        public ActorKey source;
        public AbilityDefinitionId definition;
        public Vector3 position, direction;
        public int remainingTicks;
        public float travelled;
        public byte emission, pass;
        public bool initialized;
    }
    [Serializable] sealed class Area
    {
        public uint id, activation, pulse;
        public ActorKey source;
        public AbilityDefinitionId definition;
        public Vector3 position;
        public ulong nextPulse, expires, lastStepTick;
        public bool initialized;
    }
    [Serializable] sealed class Sample
    {
        public string kind = "sample", utc, label;
        public int index;
        public bool focused;
        public Actor[] actors;
        public Shot[] shots;
        public Area[] areas;
    }
    [Serializable] sealed class Footer
    {
        public string kind = "end", utc, reason;
        public int samples;
    }
    static StreamWriter _writer;
    static double _deadline, _next;
    static int _samples;
    public static string Path { get; private set; }
    public static string Status { get; private set; } = "Not run";

    public static string Begin(string label, int seconds = 30)
    {
        if (_writer != null) throw new InvalidOperationException("End the active recording first.");
        if (!EditorApplication.isPlaying || !CapsuleMotor.Local)
            throw new InvalidOperationException("Connect an owned player in Play Mode first.");
        if (seconds < 1 || seconds > 120) throw new ArgumentOutOfRangeException(nameof(seconds));
        var root = System.IO.Path.Combine(ProjectLocation.Root, "TestResults", "AbilityAcceptance");
        Directory.CreateDirectory(root);
        Path = System.IO.Path.Combine(root, Guid.NewGuid().ToString("N") + ".jsonl");
        bool clone = !ProjectLocation.IsMainEditor;
        // Virtual Multiplayer Play Mode players share this project folder, so their source digest
        // is comparable with the main editor's. clone only records that this is not the main editor.
        var header = new Header { utc = DateTime.UtcNow.ToString("O"), project = Application.dataPath,
            label = label, clone = clone, sourceDigest = ControllerBuild.SourceDigest(), configuration = ControllerContract.Fingerprint,
            protocol = ControllerContract.Protocol, content = ControllerContract.Content };
        _writer = new StreamWriter(new FileStream(Path, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
        _samples = 0;
        _deadline = EditorApplication.timeSinceStartup + seconds;
        _next = 0;
        _writer.WriteLine(JsonUtility.ToJson(header));
        Status = "Recording: " + Path;
        EditorApplication.update += Update;
        EditorApplication.playModeStateChanged += PlayChanged;
        AssemblyReloadEvents.beforeAssemblyReload += Reloading;
        Capture(label);
        return Path;
    }
    public static void Capture(string label = "sample")
    {
        if (_writer == null) throw new InvalidOperationException("Begin a recording first.");
        if (_samples >= 2400)
        {
            End("observation-limit");
            return;
        }
        _writer.WriteLine(JsonUtility.ToJson(new Sample { utc = DateTime.UtcNow.ToString("O"), label = label,
            index = _samples++, focused = Application.isFocused,
            actors = CombatActor.Actors.Where(a => a && a.Manager && a.State.initialized).Select(a => new Actor {
                name = a.name, owner = a.Identity.owner.ToString(), id = a.ObjectId, server = a.Manager.isServer,
                owned = a.Owned, tick = a.Manager.localTick, position = a.transform.position, state = a.State }).ToArray(),
            shots = CombatProjectile.Instances.Where(s => s && s.predictionManager).Select(s => new Shot {
                id = s.id.objectId, source = s.Snapshot.source, activation = s.Snapshot.activation, pulse = s.Snapshot.pulse,
                definition = s.Snapshot.definition, emission = s.Snapshot.emission, pass = s.Snapshot.pass,
                position = s.transform.position, direction = s.Snapshot.direction, travelled = s.Snapshot.travelled,
                remainingTicks = s.Snapshot.left, initialized = s.Snapshot.initialized }).ToArray(),
            areas = CombatArea.Instances.Where(a => a && a.predictionManager).Select(a => new Area {
                id = a.id.objectId, source = a.Snapshot.source, activation = a.Snapshot.activation, pulse = a.Snapshot.pulse,
                definition = a.Snapshot.definition, position = a.transform.position, nextPulse = a.Snapshot.nextPulse,
                expires = a.Snapshot.expires, lastStepTick = a.Snapshot.lastStepTick, initialized = a.Snapshot.initialized }).ToArray() }));
    }
    static void Update()
    {
        try
        {
            double now = EditorApplication.timeSinceStartup;
            if (now >= _deadline || _samples >= 2400)
            {
                End("observation-limit");
                return;
            }
            if (now < _next) return;
            _next = now + .05;
            Capture();
        }
        catch (Exception error)
        {
            End("observation-error: " + error);
        }
    }
    public static string End(string reason = "manual-end")
    {
        EditorApplication.update -= Update;
        EditorApplication.playModeStateChanged -= PlayChanged;
        AssemblyReloadEvents.beforeAssemblyReload -= Reloading;
        if (_writer == null) return Path;
        var writer = _writer;
        _writer = null;
        Status = "Stopped (no acceptance verdict): " + reason;
        try
        {
            writer.WriteLine(JsonUtility.ToJson(new Footer { utc = DateTime.UtcNow.ToString("O"), reason = reason, samples = _samples }));
        }
        finally
        {
            writer.Dispose();
        }
        return Path;
    }
    static void PlayChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingPlayMode) End("play-ended");
    }
    static void Reloading() => End("assembly-reload");
}
