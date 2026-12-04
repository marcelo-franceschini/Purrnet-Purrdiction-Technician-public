#if CAPSULE_SMOKE_TESTS
using System;
using System.Diagnostics;
using System.IO;

namespace CapsuleGame.Combat
{
    // Diagnostic output only: no value from this journal affects gameplay. There
    // is no I/O in simulation; bounded records are written when the test stops.
    public static class AuthorityAcceptanceAudit
    {
        struct Entry
        {
            public uint actor,life,sequence,activation;
            public ulong requestTick,serverTick;
            public long acceptedCounter;
            public AbilityId ability;
            public AbilityDefinitionId definition;
            public ModifierId modifier;
        }
        [Serializable] public struct Report
        {
            public int records,dropped;
            public long frequency;
        }
        const int Capacity=131072;
        static Entry[] _entries;
        static int _count,_dropped;
        public static void Reset()
        {
            _entries=null;
            _count=_dropped=0;
        }
        public static void BeginServer()
        {
            _entries=new Entry[Capacity];
            _count=_dropped=0;
        }
        public static void Observe(uint actor,CombatState state,CombatCommand command,ulong tick)
        {
            InputPipelineJournal.Command(9, actor, command, tick);
            if(_entries==null)return;
            if(_count>=_entries.Length)
            {
                _dropped++;
                return;
            }
            _entries[_count++]=new Entry{actor=actor,life=state.life,sequence=command.sequence,activation=state.activations,requestTick=command.tick,
                serverTick=tick,acceptedCounter=SmokeMonotonicClock.Timestamp(),ability=command.ability,definition=command.definition,modifier=state
                .castModifier};
        }
        public static Report Snapshot()=>new Report{records=_count,dropped=_dropped,frequency=SmokeMonotonicClock.Frequency};
        public static void Save(string directory,string role)
        {
            if(_entries==null)return;
            using var writer=new StreamWriter(Path.Combine(directory,role+".acceptances.csv"));
            writer.WriteLine("actor,life,sequence,activation,requestTick,serverTick,ability,modifier,acceptedCounter,definition");
            for(int i=0;i<_count;i++)
            {
                var e=_entries[i];
                writer
                    .WriteLine($"{e.actor},{e.life},{e.sequence},{e.activation},{e.requestTick},{e.serverTick},{e.ability},{e.modifier},{e.acceptedCounter},{e.definition}");
            }
        }
    }
}
#endif
