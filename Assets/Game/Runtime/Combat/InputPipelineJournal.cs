#if CAPSULE_SMOKE_TESTS || CAPSULE_COMBAT_DIAGNOSTICS
using System;
using System.IO;
using System.Runtime.InteropServices;
using PurrNet.Packing;
using PurrNet.Prediction;
using UnityEngine;

namespace CapsuleGame.Combat
{
    // Bounded diagnostic/smoke storage. Monotonic clock is observation time, not simulation
    // time. Command and native-window records remain distinct; unlocalized network losses without
    // physical wire proof are kept explicit as "etapa desconhecida" in analysis. Zero I/O during gameplay.
    public static class InputPipelineJournal
    {
        struct Entry
        {
            public long counter;
            public ulong owner, tick, firstTick, originalTick, simulationTick;
            public uint actor, life, sequence, tickCount;
            public byte stage, decision, ability, modifier, trigger, command, validAim;
            public Vector3 point;
        }

        [Serializable]
        public struct Report
        {
            public bool enabled;
            public string runId;
            public int records, capacity, dropped, faults, recordBytes;
            public long residentBytes;
            public int processId;
            public ulong nativeCallbackFailures;
        }

        const int ServerCapacity = 2097152;
        const int ClientCapacity = 65536;
        static Entry[] _entries;
        static int _count, _dropped, _faults;
        static string _runId;
        static string _role;
        static string _directory;
        static int _processId;
        static uint _contextActor;
        static CombatCommand _contextCommand;
        static bool _hasContext;
        static bool _saved;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _entries = null;
            _count = _dropped = _faults = 0;
            _runId = _role = _directory = null;
            _processId = 0;
            _contextActor = 0;
            _contextCommand = default;
            _hasContext = _saved = false;
        }

        public static bool Enabled => _entries != null;

        public static void Begin(string role, string directory)
        {
            InputPipelineDiagnostics.Reset();
            _entries = null;
            _count = _dropped = _faults = 0;
            _hasContext = false;
            _saved = false;
            _role = role;
            _directory = directory;
            if (CommandLineArguments.TryGetValue(Environment.GetCommandLineArgs(), "-capsuleInputTrace") != "1")
                return;
            if (string.IsNullOrEmpty(directory))
                return;
            Directory.CreateDirectory(directory);
            _runId = Path.GetFileName(directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            using (var process = System.Diagnostics.Process.GetCurrentProcess())
                _processId = process.Id;
            _entries = new Entry[role == "server" ? ServerCapacity : ClientCapacity];
            InputPipelineDiagnostics.observed += Observe;
        }

        public static void BeginFromArgsIfEnabled(bool isServer)
        {
            string dir = CommandLineArguments.TryGetValue(Environment.GetCommandLineArgs(), "-capsuleReports");
            string role = CommandLineArguments.TryGetValue(Environment.GetCommandLineArgs(), "-capsuleSmoke")
                ?? (isServer ? "server" : "client");
            Begin(role, dir);
        }

        public static void SaveIfStarted()
        {
            if (!Enabled || _saved || string.IsNullOrEmpty(_directory))
                return;
            Save(_directory, string.IsNullOrEmpty(_role) ? "session" : _role);
        }

        static void Append(Entry entry)
        {
            if (_entries == null)
                return;
            if (_count == _entries.Length)
            {
                _dropped++;
                return;
            }
            entry.counter = SmokeMonotonicClock.Timestamp();
            _entries[_count++] = entry;
        }

        static void Observe(PredictionManager manager, byte stage, byte decision,
            ulong owner, ulong tick, ulong firstTick, uint tickCount,
            PredictedComponentID component, BitPacker bits, int origin, int length)
        {
            if (bits == null)
            {
                Append(new Entry
                {
                    stage = stage,
                    decision = decision,
                    owner = owner,
                    tick = tick,
                    firstTick = firstTick,
                    tickCount = tickCount,
                    simulationTick = manager.localTickInContext
                });
                return;
            }
            if (!component.TryGetIdentity(manager, out CapsuleMotor _))
                return;
            try
            {
                using var copy = BitPackerPool.Get();
                copy.WriteBitDataWithoutConsumingIt(new BitData(bits, origin, length));
                copy.ResetPositionAndMode(true);
                if (!Packer<bool>.Read(copy))
                    return;
                var input = Packer<CapsuleMotor.MoveInput>.Read(copy);
                Commands(stage, (uint)component.objectId, input, tick, decision, owner,
                    firstTick, tickCount, manager.localTickInContext);
            }
            catch
            {
                _faults++;
            }
        }

        public static void Commands(byte stage, uint actor, in CapsuleMotor.MoveInput input,
            ulong tick, byte decision = 1, ulong owner = 0, ulong firstTick = 0,
            uint tickCount = 1, ulong simulationTick = 0)
        {
            if (!Enabled)
                return;
            for (int i = 0; i < Math.Min((int)input.combat.count, CombatContract.MaxCommands); i++)
                Command(stage, actor, input.combat.Get(i), tick, decision, owner, firstTick, tickCount, simulationTick);
        }

        public static void Command(byte stage, uint actor, in CombatCommand command,
            ulong tick, byte decision = 1, ulong owner = 0, ulong firstTick = 0,
            uint tickCount = 1, ulong simulationTick = 0)
        {
            if (!Enabled)
                return;
            Append(new Entry
            {
                stage = stage,
                decision = decision,
                command = 1,
                actor = actor,
                life = command.life,
                sequence = command.sequence,
                originalTick = command.tick,
                ability = (byte)command.ability,
                modifier = (byte)command.modifier,
                trigger = (byte)command.trigger,
                validAim = command.validAim ? (byte)1 : (byte)0,
                point = command.point,
                owner = owner,
                tick = tick,
                firstTick = firstTick,
                tickCount = tickCount,
                simulationTick = simulationTick
            });
        }

        public static void BeginCommand(uint actor, in CombatCommand command)
        {
            if (!Enabled)
                return;
            _contextActor = actor;
            _contextCommand = command;
            _hasContext = true;
        }

        public static void ClearCommand() => _hasContext = false;

        public static void Rejected(CombatFailure failure, ulong tick)
        {
            if (_hasContext && CombatWorld.Current && CombatWorld.Current.predictionManager &&
                CombatWorld.Current.predictionManager.isServer)
                Command(9, _contextActor, _contextCommand, tick, (byte)(32 + (byte)failure));
        }

        public static void Accepted(uint actor, in CombatCommand command, ulong tick)
        {
            if (Enabled && CombatWorld.Current && CombatWorld.Current.predictionManager &&
                CombatWorld.Current.predictionManager.isServer)
                Command(9, actor, command, tick, 1);
        }

        public static Report Snapshot()
        {
            int bytes = Marshal.SizeOf<Entry>();
            return new Report
            {
                enabled = Enabled,
                runId = _runId,
                records = _count,
                capacity = _entries?.Length ?? 0,
                dropped = _dropped,
                faults = _faults,
                recordBytes = bytes,
                residentBytes = (long)(_entries?.Length ?? 0) * bytes,
                processId = _processId,
                nativeCallbackFailures = InputPipelineDiagnostics.callbackFailures
            };
        }

        public static void Save(string directory, string role)
        {
            if (!Enabled || _saved)
                return;
            _saved = true;
            InputPipelineDiagnostics.observed -= Observe;
            Directory.CreateDirectory(directory);
            using var writer = new StreamWriter(Path.Combine(directory, role + ".input-pipeline.csv"));
            writer
                .WriteLine("event,stage,decision,command,owner,actor,life,sequence,originalTick,outerTick,simulationTick,firstTick,tickCount,counter,ability," +
                "modifier,trigger,validAim,aimX,aimY,aimZ");
            for (int i = 0; i < _count; i++)
            {
                var e = _entries[i];
                writer.WriteLine(FormattableString
                    .Invariant($"{i + 1},{e.stage},{e.decision},{e.command},{e.owner},{e.actor},{e.life},{e.sequence},{e.originalTick},{e.tick},{e.simulationTick},{e.firstTick},{e.tickCount},{e.counter},{e.ability},{e.modifier},{e.trigger},{e.validAim},{e.point.x:R},{e.point.y:R},{e.point.z:R}"));
            }
            File.WriteAllText(Path.Combine(directory, role + ".input-pipeline.json"),
                Newtonsoft.Json.JsonConvert.SerializeObject(new
                {
                    schemaVersion = 1,
                    role,
                    release = ControllerContract.Release,
                    protocol = ControllerContract.Protocol,
                    platform = Application.platform.ToString(),
                    targetFrameRate = Application.targetFrameRate,
                    utc = DateTime.UtcNow.ToString("O"),
                    report = Snapshot(),
                    frequency = SmokeMonotonicClock.Frequency,
                    scope = "All owners observed in this process; window headers are not physical packet identities. Stages 0-9; decisions " +
                        "1=observed/accepted,2=inserted/resend,3=duplicate,4=old/pruned,5=future,6=no-needed-ticks,7=invalid-window,32+failure=rejected."
                }, Newtonsoft.Json.Formatting.Indented));
        }
    }
}
#endif
