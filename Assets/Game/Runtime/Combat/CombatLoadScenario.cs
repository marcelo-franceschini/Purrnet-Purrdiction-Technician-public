#if CAPSULE_SMOKE_TESTS
using System;
using System.IO;
using UnityEngine;

namespace CapsuleGame.Combat
{
    // Intent-only workload. Every role is a real client owning an ordinary pawn.
    public static class CombatLoadScenario
    {
        [Serializable] public struct Request
        {
            public uint actor,sequence,life;
            public ulong tick;
            public long emittedCounter;
            public AbilityId ability;
            public ModifierId modifier;
        }
        [Serializable] public sealed class Report
        {
            public int roleIndex,attempted,recorded,maximumRequests;
            public uint generatedSequence,jumpRequests,dashRequests;
            public bool ready,stopped,requestOverflow;
            public string mode;
        }
        // Bounded diagnostic storage: a two-hour mixed profile generates at most
        // 2,400 primary requests per client; retain headroom without per-tick I/O.
        const int RequestCapacity=8192;
        static readonly Request[] Requests=new Request[RequestCapacity];
        static readonly AbilityId[] Skills={AbilityId.Bolt,AbilityId.Ray,AbilityId.GroundBox,AbilityId.Channel,AbilityId.Charge,AbilityId.Strike};
        static readonly CombatCommandDelivery Delivery=new CombatCommandDelivery();
        static bool _hasIntent;
        static ulong _intentTick;
        static CapsuleMotor.MoveInput _intent;
        static bool _seeded,_sent,_released,_started,_stopped,_overflow;
        static int _index,_attempted,_recorded;
        static uint _sequence,_jump,_dash;
        static ulong _start,_window=ulong.MaxValue,_pressed,_lastBurst;
        static CombatActor _target;
        public static bool Enabled=>CapsuleSmokeAgent.Argument("-capsuleLoad")=="1";
        static string Mode=>CapsuleSmokeAgent.Argument("-capsuleLoadMode")??"mixed";
        public static void Reset()
        {
            _seeded=_sent=_released=_started=_stopped=_overflow=_hasIntent=false;
            Delivery.Reset();
            _intent=default;
            _intentTick=0;
            _index=_attempted=_recorded=0;
            _sequence=_jump=_dash=0;
            _start=_pressed=_lastBurst=0;
            _window=ulong.MaxValue;
            _target=null;
        }
        public static void Controls(bool started,bool stopped)
        {
            _started=started;
            _stopped=stopped;
        }
        static CombatCommand Command(AbilityId ability,CombatState s,ulong tick,TriggerKind trigger,ModifierId modifier=ModifierId.None)
            =>new CombatCommand{ability=ability,life=s.life,sequence=unchecked(++_sequence),tick=tick,trigger=trigger,modifier=modifier,validAim=true,
                point=_target?_target.transform.position:Vector3.zero};
        static void Press(ref CapsuleMotor.MoveInput input,CombatState s,ulong tick,AbilityId ability,Vector3 point)
        {
            var c=Command(ability,s,tick,TriggerKind.Press);
            c.point=point;
            input.combat.Set(input.combat.count++,c);
            _attempted++;
            InputPipelineJournal.Command(0, CapsuleMotor.Local.GetComponent<CombatActor>().ObjectId, c, tick,
                owner: CapsuleMotor.Local.owner?.id.value ?? 0);
            if(_recorded<Requests.Length)Requests[_recorded++]=new Request{actor=CapsuleMotor.Local.GetComponent<CombatActor>().ObjectId,sequence=c.sequence,
                life=c.life,tick=c.tick,emittedCounter=SmokeMonotonicClock.Timestamp(),ability=c.ability,modifier=s.selectedModifier};
            else _overflow=true;
            InputTimingProbe.Captured(c,CapsuleMotor.Local.GetComponent<CombatActor>().ObjectId);
        }
        public static bool Read(string role,CapsuleMotor.MoveState state,ref CapsuleMotor.MoveInput input)
        {
            if(!Enabled)return false;
            var pawn=CapsuleMotor.Local;
            if(!pawn||!pawn.predictionManager)
            {
                input=default;
                return true;
            }
            ulong tick=pawn.predictionManager.localTick;
            Delivery.Prune(state.combat.life,tick);
            if((!_hasIntent||_intentTick!=tick)&&pawn.GetComponent<CapsuleInputReader>().FreshCaptureReady)
            {
                _hasIntent=true;
                _intentTick=tick;
                ReadIntent(role,state,ref _intent);
                for(int i=0;i<_intent.combat.count;i++)
                    if(!Delivery.Push(_intent.combat.Get(i)))_overflow=true;
                // Re-reading a paused prediction head must not generate new IDs.
                // Held state is continuous; only frozen commands use delivery.
                _intent.combat.count=0;
            }
            input=_intent;
            // Exercise the SAME bounded four-command/six-tick delivery component
            // used by hardware controls. Never refresh identity, aim or expiry.
            Delivery.CopyInto(ref input.combat,state.combat.life,tick);
            return true;
        }
        static bool ReadIntent(string role,CapsuleMotor.MoveState state,ref CapsuleMotor.MoveInput input)
        {
            if(!Enabled)return false;
            input=new CapsuleMotor.MoveInput{hasSample=true,jumpSequence=state.jumpConsumed,dashSequence=state.dashConsumed};
            var pawn=CapsuleMotor.Local;
            if(!pawn||!pawn.predictionManager||!state.combat.Alive)return true;
            var verified=pawn.verifiedState;
            bool ConfirmedSelection(AbilityId expectedAbility,ModifierId expectedModifier)=>verified.HasValue&&
                verified.Value.combat.equipped==expectedAbility&&verified.Value.combat.equippedDefinition==AbilityDefinitionId.None&&
                verified.Value.combat.selectedModifier==expectedModifier;
            ulong tick=pawn.predictionManager.localTick;
            if(!_seeded)
            {
                _seeded=true;
                int.TryParse(role.Substring("client".Length),out _index);
                _sequence=state.combat.consumed;
                _start=tick+180+(ulong)((_index*11)%120);
            }
            if(state.combat.equippedDefinition!=AbilityDefinitionId.None)
            {
                input.combat.count=1;
                input.combat.a=Command(state.combat.equipped,state.combat,tick,TriggerKind.Equip);
                return true;
            }
            if(_stopped||tick<_start||!_started)return true;
            if(InputTimingProbe.Enabled)
            {
                if(InputTimingProbe.Consume(state.combat,tick))
                    Press(ref input,state.combat,tick,AbilityId.Bolt,pawn.transform.position+Vector3.back*10);
                return true;
            }
            if(Mode=="burst")
            {
                if(state.combat.equipped!=AbilityId.Bolt)
                {
                    input.combat.count=1;
                    input.combat.a=Command(AbilityId.Bolt,state.combat,tick,TriggerKind.Equip);
                    return true;
                }
                if(state.combat.selectedModifier!=ModifierId.None)
                {
                    input.combat.count=1;
                    input.combat.a=Command(AbilityId.None,state.combat,tick,TriggerKind.SetModifier);
                    return true;
                }
                if(ConfirmedSelection(AbilityId.Bolt,ModifierId.None)&&tick>=_lastBurst+18&&state.combat.phase==CastPhase.Ready&&tick>=state.combat.cooldowns
                    .bolt&&state.combat.mana>=5)
                {
                    _lastBurst=tick;
                    Press(ref input,state.combat,tick,AbilityId.Bolt,pawn.transform.position+Vector3.back*10);
                }
                return true;
            }
            if(!_target)
            {
                var go=GameObject.Find(_index%2==0?"Near Target B":"Near Target A");
                if(go)_target=go.GetComponent<CombatActor>();
            }
            if(!_target)return true;
            ulong window=(tick-_start)/180,age=(tick-_start)%180;
            if(window!=_window)
            {
                _window=window;
                _sent=_released=false;
            }
            var ability=Skills[(int)((window+(ulong)_index)%6)];
            var modifier=(ModifierId)((window/6+(ulong)_index)%CombatContract.ModifierCount);
            if(!_sent)
            {
                // The south side of both near targets is open ground. Players do
                // not collide; this keeps the load independent of pathfinding.
                var direction=_target.transform.position+Vector3.back*1.65f-pawn.transform.position;
                direction.y=0;
                if(direction.magnitude>.15f&&age<125)
                {
                    direction.Normalize();
                    input.move=new Vector2(direction.x,direction.z);
                    input.run=true;
                    return true;
                }
                if(state.combat.equipped!=ability)input.combat.Set(input.combat.count++,Command(ability,state.combat,tick,TriggerKind.Equip));
                if(state.combat.selectedModifier!=modifier)input.combat.Set(input.combat.count++,Command(AbilityId.None,state.combat,tick,TriggerKind
                    .SetModifier,modifier));
                // A predicted selection is not proof the server received the prior
                // Equip/SetModifier. Emit a legal load request only after its receipt.
                if(input.combat.count>0||!ConfirmedSelection(ability,modifier)||age<30||age>100||state.combat.phase!=CastPhase.Ready||tick<state.combat
                    .cooldowns.Get(ability)||state.combat.mana<CombatContract.Get(ability).cost)return true;
                _sent=true;
                _pressed=tick;
                Press(ref input,state.combat,tick,ability,_target.transform.position);
            }
            ulong held=tick-_pressed;
            input.combat.channelHeld=ability==AbilityId.Channel&&held<48;
            input.combat.chargeHeld=ability==AbilityId.Charge&&held<66;
            input.combat.validAim=true;
            input.combat.point=_target.transform.position;
            if(ability==AbilityId.Charge&&held>=66&&!_released)
            {
                _released=true;
                input.combat.Set(input.combat.count++,Command(AbilityId.Charge,state.combat,tick,TriggerKind.Release));
            }
            if(age==160&&window%8==0)
            {
                input.jumpSequence=unchecked(state.jumpConsumed+1);
                _jump++;
            }
            if(age==160&&window%8==4&&state.grounded)
            {
                input.dashSequence=unchecked(state.dashConsumed+1);
                _dash++;
            }
            return true;
        }
        public static Report Snapshot()=>new Report{roleIndex=_index,attempted=_attempted,recorded=_recorded,maximumRequests=RequestCapacity,
            generatedSequence=_sequence,jumpRequests=_jump,dashRequests=_dash,ready=_seeded,stopped=_stopped,requestOverflow=_overflow,mode=Mode};
        public static void Save(string directory,string role)
        {
            if(!Enabled)return;
            using var writer=new StreamWriter(Path.Combine(directory,role+".requests.csv"));
            writer.WriteLine("actor,sequence,life,tick,ability,modifier,emittedCounter");
            for(int i=0;i<_recorded;i++)
            {
                var r=Requests[i];
                writer.WriteLine($"{r.actor},{r.sequence},{r.life},{r.tick},{r.ability},{r.modifier},{r.emittedCounter}");
            }
        }
    }
}
#endif
