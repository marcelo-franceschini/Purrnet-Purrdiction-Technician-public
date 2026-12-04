using System;
using System.IO;
using System.Linq;
using CapsuleGame;
using PurrNet;
using PurrNet.Transports;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using CapsuleGame.Combat;

// Cross-Editor evidence channel: reads authoritative state, never sends gameplay commands.
[InitializeOnLoad]
public sealed class NetworkProbeScope : IDisposable
{
    [Serializable] public sealed class Request
    {
        public string id, owner, kind;
    }
    [Serializable] public sealed class ServerSample
    {
        public string owner, utc;
        public uint jumps, dashes;
        public Vector3 position;
        public bool grounded;
        public float missingTime, speed;
        public uint life,casts,pulses,damageDealt;
        public uint consumed,rejections;
        public ulong tick,castStartTick,phaseUntil,cooldownUntil;
        public int pendingDamage;
        public CombatFailure lastFailure;
        public int health,mana,shield;
        public CastPhase phase;
        public AbilityId equipped;
        public AbilityDefinitionId equippedDefinition;
        public ServerTarget[] targets;
    }
    [Serializable] public sealed class ServerTarget
    {
        public string name;
        public uint id,life,received;
        public int health,shield;
        public Vector3 position;
    }
    [Serializable] sealed class Result
    {
        public string id, kind, result, utc, release, configuration;
        public float blackoutSeconds;
        public ServerSample authoritative;
    }
    static NetworkProbeScope _active;
    static double _nextRead;
    public static bool Busy => _active != null;
    static string Root => Path.Combine(ProjectLocation.Root, "TestResults", "NetworkProbes");
    readonly string _basePath;
    readonly Request _request;
    readonly UDPTransport _transport;
    readonly CapsuleMotor _pawn;
    readonly NetworkSimulation _original;
    readonly EditorWindow _previous, _game;
    readonly bool _maximized;
    bool _disposed;
    Keyboard _originalKeyboard,_probeKeyboard;
    Mouse _originalMouse,_probeMouse;
    bool _keyboardEnabled,_mouseEnabled;
    public ServerSample Baseline { get; private set; }
    public string Id => _request.id;
    public string ResultPath => _basePath + ".result.json";
    public bool OwnsSamePawn => _pawn && _pawn.isOwner && CapsuleMotor.Local == _pawn;
    public void IsolateInputDevices()
    {
        if(_probeKeyboard!=null)return;
        _originalKeyboard=Keyboard.current;
        _originalMouse=Mouse.current;
        _keyboardEnabled=_originalKeyboard!=null&&_originalKeyboard.enabled;
        _mouseEnabled=_originalMouse!=null&&_originalMouse.enabled;
        if(_keyboardEnabled)InputSystem.DisableDevice(_originalKeyboard);
        if(_mouseEnabled)InputSystem.DisableDevice(_originalMouse);
        _probeKeyboard=InputSystem.AddDevice<Keyboard>("CombatProbeKeyboard");
        _probeMouse=InputSystem.AddDevice<Mouse>("CombatProbeMouse");
        _probeKeyboard.MakeCurrent();
        _probeMouse.MakeCurrent();
    }
    public NetworkProbeScope(string kind)
    {
        if (Busy) throw new InvalidOperationException("Another keyboard probe is active.");
        if (!EditorApplication.isPlaying || !CapsuleMotor.Local || Keyboard.current == null)
            throw new InvalidOperationException("Connect an owned player and keyboard first.");
        Directory.CreateDirectory(Root);
        _pawn = CapsuleMotor.Local;
        _transport = NetworkManager.main.GetComponent<UDPTransport>();
        _original = _transport.networkSimulation;
        _request = new Request { id = Guid.NewGuid().ToString("N"), owner = CapsuleMotor.Local.owner.ToString(), kind = kind };
        _basePath = Path.Combine(Root, _request.id);
        _previous = EditorWindow.focusedWindow;
        _game = EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor"));
        _maximized = _game.maximized;
        if(!_maximized)_game.maximized = true;
        _game.Focus();
        File.WriteAllText(_basePath + ".request.json", JsonUtility.ToJson(_request));
        _active = this;
        AssemblyReloadEvents.beforeAssemblyReload += Abort;
        EditorApplication.playModeStateChanged += OnPlayState;
    }
    static NetworkProbeScope() => EditorApplication.update += ObserveServer;
    static void ObserveServer()
    {
        if (!EditorApplication.isPlaying || !NetworkManager.main || !NetworkManager.main.isServer ||
            EditorApplication.timeSinceStartup < _nextRead || !Directory.Exists(Root)) return;
        _nextRead = EditorApplication.timeSinceStartup + .1;
        foreach (string path in Directory.GetFiles(Root, "*.request.json"))
        {
            string basePath = path.Substring(0, path.Length - ".request.json".Length);
            if (File.Exists(basePath + ".done")) continue;
            try
            {
                var request = JsonUtility.FromJson<Request>(File.ReadAllText(path));
                if (request == null || string.IsNullOrEmpty(request.owner)) continue;
                var pawn = UnityEngine.Object.FindObjectsByType<CapsuleMotor>().FirstOrDefault(p => p.owner.ToString() == request.owner);
                if (!pawn) continue;
                var state = pawn.Snapshot;
                File.WriteAllText(basePath + ".server.json", JsonUtility.ToJson(new ServerSample { owner = request.owner,
                    utc = DateTime.UtcNow.ToString("O"), jumps = state.jumpActivations, dashes = state.dashActivations,
                    position = pawn.transform.position, grounded = state.grounded, missingTime = state.missingTime, speed = state.velocity.magnitude,
                    life=state.combat.life,casts=state.combat.activations,pulses=state.combat.pulses,damageDealt=state.combat.damageDealt,
                    consumed=state.combat.consumed,rejections=state.combat.rejections,
                    tick=pawn.predictionManager.localTick,castStartTick=state.combat.startTick,phaseUntil=state.combat.phaseUntil,
                    cooldownUntil=state.combat.cooldowns.Get(state.combat.equipped),pendingDamage=state.combat.pendingDamage,lastFailure=state.combat
                        .lastFailure,
                    health=state.combat.health,mana=state.combat.mana,shield=state.combat.shield,phase=state.combat.phase,equipped=state.combat.equipped,
                        equippedDefinition=state.combat.equippedDefinition,
                    targets=CombatActor.Actors.Where(a=>a&&a.Manager&&a.State.initialized).Select(a=>new ServerTarget {name=a.name,id=a.ObjectId,life=a.State
                        .life,
                        received=a.State.damageReceived,health=a.State.health,shield=a.State.shield,position=a.transform.position}).ToArray() }));
            }
            catch (Exception e) when (e is IOException || e is ArgumentException) { } // Retry an incomplete peer write.
        }
    }
    public ServerSample ReadServer()
    {
        try
        {
            if (!File.Exists(_basePath + ".server.json")) return null;
            var sample = JsonUtility.FromJson<ServerSample>(File.ReadAllText(_basePath + ".server.json"));
            if (sample == null || sample.owner != _request.owner || !DateTime.TryParse(sample.utc, null,
                System.Globalization.DateTimeStyles.RoundtripKind, out var stamp) || (DateTime.UtcNow - stamp).TotalSeconds > 1) return null;
            Baseline ??= sample;
            return sample;
        }
        catch (Exception e) when (e is IOException || e is ArgumentException)
        {
            return null;
        }
    }
    public bool ServerAgrees(uint jumps, uint dashes)
    {
        var sample = ReadServer();
        return sample != null && sample.jumps == jumps && sample.dashes == dashes && CapsuleMotor.Local &&
            Vector3.Distance(sample.position, CapsuleMotor.Local.transform.position) < .05f;
    }
    public void SetSimulation(NetworkSimulation settings) => _transport.networkSimulation = settings;
    public void RestoreSimulation()
    {
        if (_transport) _transport.networkSimulation = _original;
    }
    public void Finish(string result, float blackoutSeconds = 0)
    {
        if (_disposed) return;
        try
        {
            File.WriteAllText(_basePath + ".result.json", JsonUtility.ToJson(new Result { id = _request.id,
                kind = _request.kind, result = result, utc = DateTime.UtcNow.ToString("O"),
                release = ControllerContract.Release, configuration = ControllerContract.Fingerprint,
                blackoutSeconds = blackoutSeconds, authoritative = ReadServer() }, true));
            File.WriteAllText(_basePath + ".done", result);
        }
        finally
        {
            Dispose();
        }
    }
    void OnPlayState(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingPlayMode) Abort();
    }
    void Abort() => Finish("FAIL probe interrupted");
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        RestoreSimulation();
        if (Keyboard.current != null) InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
        if(Mouse.current!=null)InputSystem.QueueStateEvent(Mouse.current,new MouseState {position=Mouse.current.position.ReadValue()});
        if(_probeKeyboard!=null)InputSystem.RemoveDevice(_probeKeyboard);
        if(_probeMouse!=null)InputSystem.RemoveDevice(_probeMouse);
        if(_originalKeyboard!=null)
        {
            if(_keyboardEnabled)InputSystem.EnableDevice(_originalKeyboard);
            _originalKeyboard.MakeCurrent();
        }
        if(_originalMouse!=null)
        {
            if(_mouseEnabled)InputSystem.EnableDevice(_originalMouse);
            _originalMouse.MakeCurrent();
        }
        AssemblyReloadEvents.beforeAssemblyReload -= Abort;
        EditorApplication.playModeStateChanged -= OnPlayState;
        if (_game&&_game.maximized!=_maximized) _game.maximized = _maximized;
        if (_previous) _previous.Focus();
        if (_active == this) _active = null;
    }
}
