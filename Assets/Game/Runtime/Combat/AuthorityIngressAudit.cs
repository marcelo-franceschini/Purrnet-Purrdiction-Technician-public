#if CAPSULE_SMOKE_TESTS
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CapsuleGame.Combat
{
    // Test-only observation immediately before authoritative sanitization. These
    // bounded counters never authorize or change an input or simulation state.
    public static class AuthorityIngressAudit
    {
        [Serializable] public struct Report
        {
            public ulong samples,nonfiniteMovement,extremeMovement,oversizedBatch,nonfiniteAim,claimedPressModifier;
            public uint lastSuspiciousObject;
            public int commandsUnique,commandOverflow,conflictingCommands;
            public uint[] rejectionsByReason;
        }
        struct CommandRecord
        {
            public uint actor,life,sequence;
            public ulong requestTick,simulationTick;
            public AbilityId ability;
            public TriggerKind trigger;
            public ModifierId modifier;
            public long counter;
        }
        // Two-hour, thirty-client mixed qualification includes equipment and
        // modifier commands in addition to primary requests. This is test-only.
        const int Capacity=262144;
        static CommandRecord[] _commands;
        static Dictionary<(uint,uint,uint),int> _indices;
        static int _count;
        static uint[] _rejections;
        static Report _report;
        public static void Reset()
        {
            _report=default;
            _commands=null;
            _indices=null;
            _count=0;
            _rejections=new uint[18];
        }
        public static void BeginServer()
        {
            _commands??=new CommandRecord[Capacity];
            _indices??=new Dictionary<(uint,uint,uint),int>(Capacity);
        }
        public static Report Snapshot()
        {
            var result=_report;
            result.commandsUnique=_count;
            result.rejectionsByReason=_rejections;
            return result;
        }
        public static void Rejected(CombatFailure reason)
        {
            if(CombatWorld.Current&&CombatWorld.Current.predictionManager&&CombatWorld.Current.predictionManager.isServer&&(int)reason<_rejections
                .Length)_rejections[(int)reason]++;
        }
        static void Command(uint actor,in CombatCommand command)
        {
            if(_commands==null)BeginServer();
            var key=(actor,command.life,command.sequence);
            if(_indices.TryGetValue(key,out int index))
            {
                var old=_commands[index];
                if(old.requestTick!=command.tick||old.ability!=command.ability||old.trigger!=command.trigger||old.modifier!=command.modifier)_report
                    .conflictingCommands++;
                return;
            }
            if(_count==Capacity)
            {
                _report.commandOverflow++;
                return;
            }
            _indices.Add(key,_count);
            _commands[_count++]=new CommandRecord{actor=actor,life=command.life,sequence=command.sequence,requestTick=command.tick,simulationTick=CombatWorld
                .Current.predictionManager.localTickInContext,ability=command.ability,trigger=command.trigger,modifier=command.modifier,
                counter=SmokeMonotonicClock.Timestamp()};
        }
        public static void Observe(uint objectId,in CapsuleMotor.MoveInput input)
        {
            _report.samples++;
            bool suspicious=false;
            if(!float.IsFinite(input.move.x)||!float.IsFinite(input.move.y))
            {
                _report.nonfiniteMovement++;
                suspicious=true;
            }
            else if(Mathf.Abs(input.move.x)>1||Mathf.Abs(input.move.y)>1)
            {
                _report.extremeMovement++;
                suspicious=true;
            }
            if(input.combat.count>CombatContract.MaxCommands)
            {
                _report.oversizedBatch++;
                suspicious=true;
            }
            for(int i=0;i<Mathf.Min(input.combat.count,CombatContract.MaxCommands);i++)
            {
                var c=input.combat.Get(i);
                Command(objectId,c);
                if(c.validAim&&!CombatContract.Finite(c.point))
                {
                    _report.nonfiniteAim++;
                    suspicious=true;
                }
                if(c.trigger==TriggerKind.Press&&c.modifier!=ModifierId.None)
                {
                    _report.claimedPressModifier++;
                    suspicious=true;
                }
            }
            if(suspicious)_report.lastSuspiciousObject=objectId;
        }
        public static void Save(string directory,string role)
        {
            if(_commands==null)return;
            using var writer=new StreamWriter(Path.Combine(directory,role+".ingress.csv"));
            writer.WriteLine("actor,life,sequence,requestTick,simulationTick,ability,trigger,modifier,counter");
            for(int i=0;i<_count;i++)
            {
                var c=_commands[i];
                writer.WriteLine($"{c.actor},{c.life},{c.sequence},{c.requestTick},{c.simulationTick},{c.ability},{c.trigger},{c.modifier},{c.counter}");
            }
        }
    }
}
#endif
