#if CAPSULE_SMOKE_TESTS
using System;
using System.IO;
using System.Linq;
using PurrNet;
using PurrNet.Transports;
using UnityEngine;
using UnityEngine.SceneManagement;
using CapsuleGame.Combat;
using PurrNet.Modules;
using PurrNet.Prediction;

namespace CapsuleGame
{
    // Compiled ONLY into explicitly requested smoke-test artifacts, never ordinary builds.
    public sealed class CapsuleSmokeAgent : MonoBehaviour
    {
        [Serializable] public sealed class Pawn
        {
            public string owner;
            public bool mine, grounded;
            public Vector3 position, spawn;
            public uint jumps, dashes, recovery;
            public float missingTime;
        }
        [Serializable] public sealed class Sample
        {
            public string role, release, configuration, utc;
            public bool server, complete;
            public int players;
            public Pawn[] pawns;
            public CombatSmokeScenario.Report combat;
            public double rttMilliseconds;
            public long managedBytes,nativeBytes;
            public long transportPayloadSent,transportPayloadReceived;
            public ulong starvationJumps,minLeadSnaps,leadPauses,clockSkippedTicks,clockRecoveredTicks;
            public bool impairmentActive;
            public int latencyMin,latencyMax,lossPercent;
            public ulong simulationTick,verifiedTick,inputSends,inputBytes,inputTicks,redundancyTicks,maxAckLagTicks;
            public long rollbackBatches;
            public int gc0,gc1,gc2,maxPlayers,maxActors,maxBolts,maxAreas;
            public string connection;
            public CombatLoadScenario.Report load;
            public AuthorityAttackScenario.Report authority;
            public AuthorityIngressAudit.Report ingress;
            public AuthorityAcceptanceAudit.Report acceptanceAudit;
            public long clockCounter,clockFrequency;
            public InputPipelineJournal.Report inputPipeline;
        }
        static CapsuleSmokeAgent _instance;
        static readonly string[] Arguments=Environment.GetCommandLineArgs();
        string _role, _directory;
        float _started, _nextSample;
        double _inputStart = -1;
        uint _jump, _dash;
        bool _jumped, _dashed, _complete;
        bool _telemetry;
        long _allocatedStart;
        long _payloadSent,_payloadReceived;
        ITransport _observedTransport;
        PredictionManager _world;
        long _rollbackBatches;
        bool _savedRequests;
        NetworkSimulation _configuredSimulation;
        bool _faultActive;
        bool _measurementStarted;
        readonly CombatCommandDelivery _combatDelivery=new CombatCommandDelivery();
        public static string Argument(string name)
        {
            var args = Arguments;
            int index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Initialize()
        {
            _instance = null;
            CombatSmokeScenario.Reset();
            CombatLoadScenario.Reset();
            AuthorityAttackScenario.Reset();
            AuthorityIngressAudit.Reset();
            AuthorityAcceptanceAudit.Reset();
            string role = Argument("-capsuleSmoke");
            if (string.IsNullOrEmpty(role)) return;
            var agent = new GameObject("Build smoke coordinator").AddComponent<CapsuleSmokeAgent>();
            DontDestroyOnLoad(agent.gameObject);
            agent._role = role;
            agent._directory = Argument("-capsuleReports") ?? throw new InvalidOperationException("Smoke report directory required.");
            InputPipelineJournal.Begin(role, agent._directory);
            Directory.CreateDirectory(agent._directory);
            agent._started = Time.realtimeSinceStartup;
            _instance = agent;
            Application.logMessageReceived += agent.OnLog;
            SceneManager.sceneLoaded += agent.OnSceneLoaded;
        }
        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            var network = NetworkManager.main;
            if (!ushort.TryParse(Argument("-capsulePort"), out var port) || port == 0)
                throw new InvalidOperationException("An explicit smoke-test port is required.");
            network.GetComponent<UDPTransport>().serverPort = port;
            if(_role!="server"&&!string.IsNullOrEmpty(Argument("-capsuleRemoteAddress"))
                )network.GetComponent<UDPTransport>().address=Argument("-capsuleRemoteAddress");
            _observedTransport=network.GetComponent<UDPTransport>().transport;
            if(_observedTransport!=null)
            {
                _observedTransport.onDataSent+=OnSent;
                _observedTransport.onDataReceived+=OnReceived;
            }
            int.TryParse(Argument("-capsuleLatency"),out var delay);
            int.TryParse(Argument("-capsuleJitter"),out var jitter);
            int.TryParse(Argument("-capsuleLoss"),out var loss);
            if(delay>0||loss>0)
            {
                var simulation=NetworkSimulation.@default;
                simulation.includeInBuild=true;
                simulation.simulateLatency=delay>0;
                simulation.minLatency=Mathf.Max(0,delay-jitter);
                simulation.maxLatency=Mathf.Max(simulation.minLatency+1,delay+jitter);
                simulation.simulatePacketLoss=loss>0;
                simulation.packetLossChance=Mathf.Clamp(loss,0,100);
                network.GetComponent<UDPTransport>().networkSimulation=simulation;
            }
            _configuredSimulation=network.GetComponent<UDPTransport>().networkSimulation;
            if(_role=="server")
            {
                AuthorityAcceptanceAudit.BeginServer();
                AuthorityIngressAudit.BeginServer();
            }
            InputTimingProbe.Begin(_role,_directory);
            if(CombatLoadScenario.Enabled&&!Application.isEditor&&_role!="server")
            {
                Application.targetFrameRate=int.TryParse(Argument("-capsuleClientFps"),out var fps)?Mathf.Clamp(fps,15,120):30;
                QualitySettings.vSyncCount=0;
            }
#if CAPSULE_COMBAT_DIAGNOSTICS
            if(Argument("-capsuleTrace")=="0")CombatTraceHub.Enabled=false;
#endif
            if (_role == "server") return;
            // The installed PurrNet treats batchmode regular players as servers.
            // Test clients therefore select their role explicitly, before NetworkManager.Start.
            network.startServerFlags = network.startClientFlags = StartFlags.None;
            network.StartClient();
        }
        public static void ModifyAdmission(ref LabAdmission payload)
        {
            if (!_instance) return;
            if (_instance._role == "reject-protocol") payload.protocol++;
            if (_instance._role == "reject-config") payload.configuration = "incompatible";
            if (_instance._role == "reject-content") payload.content = "incompatible";
        }
        public static bool TryRead(CapsuleMotor.MoveState state, ref CapsuleMotor.MoveInput input)
        {
            if (!_instance || !_instance._role.StartsWith("client", StringComparison.Ordinal)) return false;
            var agent = _instance;
            if(AuthorityAttackScenario.Read(state,ref input))return true;
            // LoadScenario owns its single delivery cache and checks overflow.
            if(CombatLoadScenario.Read(agent._role,state,ref input))return true;
            if(CombatSmokeScenario.Read(agent._role,state,ref input))
            {
                var motor=CapsuleMotor.Local;
                ulong tick=motor&&motor.predictionManager?motor.predictionManager.localTick:0;
                agent._combatDelivery.Prune(state.combat.life,tick);
                for(int i=0;i<input.combat.count;i++)
                    if(!agent._combatDelivery.Push(input.combat.Get(i)))throw new InvalidOperationException("Functional smoke command delivery overflow");
                agent._combatDelivery.CopyInto(ref input.combat,state.combat.life,tick);
                return true;
            }
            if (agent._inputStart < 0)
            {
                agent._inputStart = Time.realtimeSinceStartupAsDouble;
                agent._jump = state.jumpConsumed;
                agent._dash = state.dashConsumed;
            }
            double time = Time.realtimeSinceStartupAsDouble - agent._inputStart;
            if (time >= 1 && !agent._jumped)
            {
                agent._jump++;
                agent._jumped = true;
            }
            if (time >= 2 && !agent._dashed)
            {
                agent._dash++;
                agent._dashed = true;
            }
            input.hasSample = true;
            input.jumpSequence = agent._jump;
            input.dashSequence = agent._dash;
            input.move = time < .6 || time >= 3 && time < 3.6 ? Vector2.right : Vector2.zero;
            input.run = time >= 3 && time < 3.6;
            return true;
        }
        void OnLog(string condition, string trace, LogType type)
        {
            if(type==LogType.Warning)File.AppendAllText(Path.Combine(_directory,_role+".warnings.txt"),condition+"\n"+trace+"\n");
            if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
            if(_role=="server"&&type==LogType.Error&&condition.Contains("Trying to receive client RPC")&&condition.Contains("SendFrameToRemote")&&condition
                .Contains("on server.")&&File.Exists(Path.Combine(_directory,"expected-forged-frame-denial.txt")))
            {
                File.AppendAllText(Path.Combine(_directory,"expected-frame-denials.log"),condition+"\n"+trace+"\n");
                return;
            }
            // This package logs an intentional authentication denial as Error. Permit only
            // that exact message during a coordinator-declared negative admission test.
            if (_role == "server" && type == LogType.Error &&
                condition.StartsWith("[AuthModule] Authentication failed for conn ", StringComparison.Ordinal) &&
                File.Exists(Path.Combine(_directory, "expected-denial.txt")))
            {
                File.AppendAllText(Path.Combine(_directory, "expected-denials.log"), condition + "\n");
                return;
            }
            File.AppendAllText(Path.Combine(_directory, _role + ".error.txt"), condition + "\n" + trace + "\n");
        }
        void Update()
        {
            float.TryParse(Argument("-capsuleSoakSeconds"),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,
                out var soak);
            // The exhaustive modifier scenario waits for real status expiry/respawns.
            float smokeDeadline=CombatLoadScenario.Enabled||AuthorityAttackScenario.Enabled?Mathf.Max(900,soak+600):Combat.ModifierSmokeScenario.Enabled?480:
                Mathf.Max(90,soak+120);
            if (Time.realtimeSinceStartup - _started > smokeDeadline)
            {
                Application.Quit(2);
                return;
            }
            if (File.Exists(Path.Combine(_directory, _role + ".quit")))
            {
                SaveRequests();
                FinishTelemetry();
                Application.Quit(0);
                return;
            }
            var network = NetworkManager.main;
            if (!network || Time.realtimeSinceStartup < _nextSample) return;
            AuthorityAttackScenario.Update(_role,_directory);
            if(CombatLoadScenario.Enabled)CombatLoadScenario.Controls(File.Exists(Path.Combine(_directory,"load-start")),File.Exists(Path.Combine(_directory,
                "load-stop")));
            if(!_world)
            {
                _world=FindAnyObjectByType<PredictionManager>();
                if(_world)_world.onRollbackFinished+=OnRollback;
            }
            bool fault=File.Exists(Path.Combine(_directory,_role+".outage"));
            if(fault!=_faultActive)
            {
                _faultActive=fault;
                var simulation=_configuredSimulation;
                if(fault)
                {
                    simulation.includeInBuild=true;
                    simulation.simulatePacketLoss=true;
                    simulation.packetLossChance=100;
                }
                network.GetComponent<UDPTransport>().networkSimulation=simulation;
            }
            if(!_telemetry&&Time.realtimeSinceStartup-_started>3&&(network.isServer||network.isClient))
            {
                var world=FindAnyObjectByType<PredictionManager>();
                if(world)
                {
                    PredictionPerformanceTelemetry.Begin(world);
                    _allocatedStart=GC.GetAllocatedBytesForCurrentThread();
                    _telemetry=true;
                }
            }
            if(CombatLoadScenario.Enabled&&!_measurementStarted&&_telemetry&&File.Exists(Path.Combine(_directory,"measurement.start")))
            {
                FinishTelemetry("-warmup");
                PredictionPerformanceTelemetry.Begin(_world);
                _allocatedStart=GC.GetAllocatedBytesForCurrentThread();
                _telemetry=true;
                _measurementStarted=true;
            }
            _nextSample = Time.realtimeSinceStartup + (CombatLoadScenario.Enabled?1f:.2f);
            if (_role.StartsWith("reject-", StringComparison.Ordinal))
            {
                var denial = network.GetComponent<LocalLabAuthenticator>().LastDenial;
                if (denial.HasValue)
                {
                    bool empty = network.players.Count == 0 && !CapsuleMotor.Local;
                    File.WriteAllText(Path.Combine(_directory, _role + ".result.txt"), (empty ? "PASS " : "FAIL ") + denial);
                    Application.Quit(empty ? 0 : 1);
                }
                return;
            }
            if (_inputStart >= 0 && Time.realtimeSinceStartupAsDouble - _inputStart > 6) _complete = true;
            if(CombatSmokeScenario.Enabled)_complete=CombatSmokeScenario.Complete;
            if(CombatLoadScenario.Enabled)_complete=CombatLoadScenario.Snapshot().ready;
            var sample = new Sample { role = _role, release = ControllerContract.Release, configuration = ControllerContract.Fingerprint,
                inputPipeline = InputPipelineJournal.Snapshot(),
                utc = DateTime.UtcNow.ToString("O"), server = network.isServer, players = network.players.Count, complete = _complete,combat=CombatSmokeScenario
                    .Snapshot(),
                rttMilliseconds=network.TryGetModule<TickManager>(out var ticks,false)?ticks.rtt*1000:0,
                managedBytes=GC.GetTotalMemory(false),nativeBytes=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong(),
                transportPayloadSent=_payloadSent,transportPayloadReceived=_payloadReceived,
                starvationJumps=FindAnyObjectByType<PredictionManager>()?.starvationJumpsTotal??0,
                minLeadSnaps=FindAnyObjectByType<PredictionManager>()?.minLeadSnapsTotal??0,
                leadPauses=FindAnyObjectByType<PredictionManager>()?.leadPausesTotal??0,
                impairmentActive=network.GetComponent<UDPTransport>().networkSimulation.ShouldApply()&&network.GetComponent<UDPTransport>().networkSimulation
                    .isActive,
                latencyMin=network.GetComponent<UDPTransport>().networkSimulation.minLatency,latencyMax=network.GetComponent<UDPTransport>().networkSimulation
                    .maxLatency,
                lossPercent=network.GetComponent<UDPTransport>().networkSimulation.simulatePacketLoss?network.GetComponent<UDPTransport>().networkSimulation
                    .packetLossChance:0,
                simulationTick=_world?_world.localTick:0,verifiedTick=_world?_world.verifiedServerTick:0,inputSends=_world?_world.inputSendsTotal:0,
                    inputBytes=_world?_world.inputBytesSentTotal:0,inputTicks=_world?_world.inputTicksSentTotal:0,
                clockSkippedTicks=_world?_world.inputClockSkippedTicksTotal:0,clockRecoveredTicks=_world?_world.inputClockRecoveredTicksTotal:0,
                    redundancyTicks=_world?_world.inputRedundancyTickCount:0,maxAckLagTicks=_world?_world.lastMaxAckLagTicks:0,rollbackBatches=_rollbackBatches,
                gc0=GC.CollectionCount(0),gc1=GC.CollectionCount(1),gc2=GC.CollectionCount(2),maxPlayers=ControllerContract.MaxPlayers,maxActors=CombatContract
                    .MaxActors,maxBolts=CombatContract.MaxBolts,maxAreas=CombatContract.MaxAreas,connection=network.clientState.ToString(),
                    load=CombatLoadScenario.Snapshot(),authority=AuthorityAttackScenario.Snapshot(),ingress=AuthorityIngressAudit.Snapshot(),
                    acceptanceAudit=AuthorityAcceptanceAudit.Snapshot(),clockCounter=SmokeMonotonicClock.Timestamp(),clockFrequency=SmokeMonotonicClock
                    .Frequency,
                pawns = FindObjectsByType<CapsuleMotor>().Where(p=>!CombatLoadScenario.Enabled||network.isServer||p.isOwner).OrderBy(p => p.owner.ToString())
                    .Select(p => new Pawn
                { owner = p.owner.ToString(), mine = p.isOwner, position = p.transform.position, spawn = p.Snapshot.spawn, grounded = p.Snapshot.grounded,
                    jumps = p.Snapshot.jumpActivations, dashes = p.Snapshot.dashActivations, recovery = p.Snapshot.recoverySequence,
                    missingTime = p.Snapshot.missingTime }).ToArray() };
            File.WriteAllText(Path.Combine(_directory, _role + ".json"), JsonUtility.ToJson(sample, true));
        }
        void OnDestroy()
        {
            SaveRequests();
            FinishTelemetry();
            Application.logMessageReceived -= OnLog;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if(_world)_world.onRollbackFinished-=OnRollback;
            if(_observedTransport!=null)
            {
                _observedTransport.onDataSent-=OnSent;
                _observedTransport.onDataReceived-=OnReceived;
            }
        }
        void OnSent(Connection connection,ByteData data,bool asServer)=>_payloadSent+=data.length;
        void OnReceived(Connection connection,ByteData data,bool asServer)=>_payloadReceived+=data.length;
        void OnRollback()=>_rollbackBatches++;
        void SaveRequests()
        {
            if(_savedRequests)return;
            _savedRequests=true;
            InputTimingProbe.Save();
            CombatLoadScenario.Save(_directory,_role);
            AuthorityAcceptanceAudit.Save(_directory,_role);
            AuthorityIngressAudit.Save(_directory,_role);
            InputPipelineJournal.Save(_directory,_role);
        }
        void FinishTelemetry(string suffix="")
        {
            if(!_telemetry||!PredictionPerformanceTelemetry.isCollecting)return;
            long allocated=GC.GetAllocatedBytesForCurrentThread()-_allocatedStart;
            var result=PredictionPerformanceTelemetry.End();
            _telemetry=false;
            File.WriteAllText(Path.Combine(_directory,_role+suffix+".performance.json"),JsonUtility.ToJson(result,true));
            File.WriteAllText(Path.Combine(_directory,_role+suffix+".allocation.txt"),
                "Main-thread managed bytes including smoke sampling/JSON/diagnostics: "+allocated);
        }
    }
}
#endif
