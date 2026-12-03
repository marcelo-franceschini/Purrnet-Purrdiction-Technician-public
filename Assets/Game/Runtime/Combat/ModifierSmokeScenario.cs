#if CAPSULE_SMOKE_TESTS
using System;
using System.Collections.Generic;
using PurrNet;
using UnityEngine;

namespace CapsuleGame.Combat
{
    // Ordinary input only. Outcomes are read from verified actor snapshots.
    public static class ModifierSmokeScenario
    {
        [Serializable] public sealed class Case
        {
            public int index,damage,expected,pulses;
            public string ability,modifier;
            public bool statusSeen,secondaryStatusSeen,selectionChanged,unexpectedStatus,passed;
        }
        [Serializable] public sealed class Report
        {
            public bool complete;
            public int stage,preparationDamage,preparationCasts;
            public string failure;
            public Case[] cases;
        }
        static readonly AbilityId[] Skills={AbilityId.Bolt,AbilityId.Ray,AbilityId.GroundBox,AbilityId.Channel,AbilityId.Charge,AbilityId.Strike};
        const int PairCount=6*CombatContract.ModifierCount;
        static readonly List<Case> Cases=new List<Case>(PairCount+3);
        static int _stage,_prepDamage,_prepCasts;
        public static bool ShieldObserved{get;private set;}
        static uint _sequence,_before,_secondaryBefore,_received,_pulses,_prepBefore,_prepReceived;
        static ulong _began,_prepAt;
        static bool _seeded,_sent,_released,_reset,_seen,_secondarySeen,_secondarySent,_prepSent,_unexpected;
        static CombatActor _target;
        static string _failure;
        static double _readyAt;
        public static bool Enabled=>CapsuleSmokeAgent.Argument("-capsuleModifierMatrix")=="1";
        public static bool Complete=>_stage>=PairCount+3;
        public static int Stage=>_stage;
        public static string Failure=>_failure;
        public static void Reset()
        {
            _stage=_prepDamage=_prepCasts=0;
            _sequence=_before=_secondaryBefore=_received=_pulses=_prepBefore=_prepReceived=0;
            _began=_prepAt=0;
            ShieldObserved=false;
            _seeded=_sent=_released=_reset=_seen=_secondarySeen=_secondarySent=_prepSent=_unexpected=false;
            _readyAt=0;
            _target=null;
            _failure=null;
            Cases.Clear();
        }
        static CombatCommand Command(AbilityId id,uint life,ulong tick,TriggerKind trigger,ModifierId modifier=ModifierId.None)
            =>new CombatCommand{sequence=unchecked(++_sequence),life=life,tick=tick,ability=id,trigger=trigger,modifier=modifier,validAim=true,point=_target
                .transform.position};
        static void Select(ref CapsuleMotor.MoveInput input,CombatState state,ulong tick,AbilityId ability,ModifierId modifier)
        {
            if(state.equipped!=ability||state.equippedDefinition!=AbilityDefinitionId.None)input.combat.Set(input.combat.count++,Command(ability,state.life,
                tick,TriggerKind.Equip));
            if(state.selectedModifier!=modifier)input.combat.Set(input.combat.count++,Command(AbilityId.None,state.life,tick,TriggerKind.SetModifier,modifier));
        }
        public static bool Read(string role,CapsuleMotor.MoveState state,ref CapsuleMotor.MoveInput input)
        {
            input.hasSample=true;
            input.move=Vector2.zero;
            input.run=false;
            input.jumpSequence=state.jumpConsumed;
            input.dashSequence=state.dashConsumed;
            input.combat=default;
            var pawn=CapsuleMotor.Local;
            if(!pawn||!pawn.predictionManager||!state.combat.Alive||Complete||_failure!=null)return true;
            ShieldObserved|=state.combat.shield>0;
            if(!_seeded)
            {
                _seeded=true;
                _sequence=state.combat.consumed;
                _readyAt=Time.realtimeSinceStartupAsDouble+2;
            }
            if(Time.realtimeSinceStartupAsDouble<_readyAt)return true;
            // Independent open lanes avoid the other principal's dummy intercepting
            // an intentionally long-lived projectile before the paired ray arrives.
            string targetName=role=="client2"?"Near Target B":"Near Target A";
            if(!_target||_target.name!=targetName)
            {
                var go=GameObject.Find(targetName);
                _target=go?go.GetComponent<CombatActor>():null;
            }
            if(!_target)return true;
            var targetSnapshot=_target.VerifiedTargetState;
            var ownerSnapshot=pawn.verifiedState;
            if(!targetSnapshot.HasValue||!ownerSnapshot.HasValue)return true;
            var target=targetSnapshot.Value;
            var verified=ownerSnapshot.Value.combat;
            ulong tick=pawn.predictionManager.localTick,serverTick=pawn.predictionManager.verifiedServerTick;
            if(_prepSent)
            {
                if(verified.accepted.bolt==_prepBefore+1&&target.damageReceived!=_prepReceived&&tick-_prepAt>=6)
                {
                    _prepDamage+=(int)unchecked(target.damageReceived-_prepReceived);
                    _prepCasts++;
                    _prepSent=false;
                }
                else if(tick-_prepAt>600)_failure="Preparation shot not accepted once";
                return true;
            }
            if(!target.Alive)return true;
            bool overlap=_stage>=PairCount;
            AbilityId ability=overlap?(_stage==PairCount?AbilityId.Bolt:_stage==PairCount+1?AbilityId.GroundBox:AbilityId.Charge):Skills[_stage%6];
            ModifierId modifier=overlap?ModifierId.Slow:(ModifierId)(_stage/6);
            AbilityId secondary=_stage==PairCount+1?AbilityId.Bolt:AbilityId.Ray;
            if(!_sent)
            {
                if(target.dotNextTick!=0||target.slowUntil>serverTick||target.stunUntil>serverTick||target.silenceUntil>serverTick||target
                    .bindUntil>serverTick)return true;
                int threshold=CombatContract.Get(ability).damage*(ability==AbilityId.Channel?7:1)+(overlap?CombatContract.Get(secondary).damage:6);
                if(target.health<=threshold)
                {
                    Select(ref input,state.combat,tick,AbilityId.Bolt,ModifierId.None);
                    if(input.combat.count>0||state.combat.phase!=CastPhase.Ready||tick<state.combat.cooldowns.bolt)return true;
                    _prepBefore=verified.accepted.bolt;
                    _prepReceived=target.damageReceived;
                    _prepAt=tick;
                    _prepSent=true;
                    input.combat.count=1;
                    input.combat.a=Command(AbilityId.Bolt,state.combat.life,tick,TriggerKind.Press);
                    return true;
                }
                Vector3 direction=_target.transform.position-pawn.transform.position;
                direction.y=0;
                if(overlap)
                {
                    Vector3 toLane=_target.transform.position+Vector3.back*8-pawn.transform.position;
                    toLane.y=0;
                    if(toLane.magnitude>.15f)
                    {
                        toLane.Normalize();
                        input.move=new Vector2(toLane.x,toLane.z);
                        input.run=true;
                        return true;
                    }
                }
                float range=ability==AbilityId.Strike?1.8f:ability==AbilityId.GroundBox?10.5f:18;
                if(direction.magnitude>range)
                {
                    direction.Normalize();
                    input.move=new Vector2(direction.x,direction.z);
                    input.run=true;
                    return true;
                }
                Select(ref input,state.combat,tick,ability,modifier);
                if(input.combat.count>0||state.combat.phase!=CastPhase.Ready||tick<state.combat.cooldowns.Get(ability))return true;
                _before=verified.accepted.Get(ability);
                _secondaryBefore=verified.accepted.Get(secondary);
                _received=target.damageReceived;
                _pulses=verified.pulses;
                _began=tick;
                _sent=true;
                _seen=_secondarySeen=_released=_reset=_secondarySent=_unexpected=false;
                input.combat.count=1;
                input.combat.a=Command(ability,state.combat.life,tick,TriggerKind.Press);
            }
            ulong age=tick-_began;
            input.combat.channelHeld=ability==AbilityId.Channel&&age<42;
            input.combat.chargeHeld=ability==AbilityId.Charge&&age<72;
            input.combat.validAim=true;
            input.combat.point=_target.transform.position;
            if(age>0&&!_reset&&modifier!=ModifierId.None)
            {
                _reset=true;
                input.combat.Set(input.combat.count++,Command(AbilityId.None,state.combat.life,tick,TriggerKind.SetModifier));
            }
            if(ability==AbilityId.Charge&&age>=72&&!_released)
            {
                _released=true;
                input.combat.Set(input.combat.count++,Command(AbilityId.Charge,state.combat.life,tick,TriggerKind.Release));
            }
            if(overlap&&!_secondarySent&&age>=(ability==AbilityId.Charge?80u:ability==AbilityId.GroundBox?14u:8u)&&state.combat.phase==CastPhase.Ready)
            {
                Select(ref input,state.combat,tick,secondary,ModifierId.Stun);
                if(state.combat.equipped==secondary&&state.combat.selectedModifier==ModifierId.Stun&&tick>=state.combat.cooldowns.Get(secondary))
                {
                    _secondarySent=true;
                    input.combat.Set(input.combat.count++,Command(secondary,state.combat.life,tick,TriggerKind.Press));
                }
            }
            bool observed=modifier switch
            {
                ModifierId.None=>target.slowUntil==0&&target.stunUntil==0&&target.silenceUntil==0&&target.dotNextTick==0&&target.bindUntil==0,
                ModifierId.Slow=>target.slowUntil>serverTick,
                ModifierId.Stun=>target.stunUntil>serverTick,
                ModifierId.Silence=>target.silenceUntil>serverTick,
                ModifierId.Bind=>target.bindUntil>serverTick,
                _=>target.dotNextTick>0
            };
            _seen|=observed;
            _secondarySeen|=overlap&&target.stunUntil>serverTick;
            _unexpected|=modifier!=ModifierId.Slow&&target.slowUntil>serverTick||
                modifier!=ModifierId.Stun&&!overlap&&target.stunUntil>serverTick||
                modifier!=ModifierId.Silence&&target.silenceUntil>serverTick||
                modifier!=ModifierId.DamageOverTime&&target.dotNextTick>0||modifier!=ModifierId.Bind&&target.bindUntil>serverTick;
            ulong wait=overlap?260u:modifier==ModifierId.DamageOverTime?300u:modifier==ModifierId.Slow?230u:modifier==ModifierId.Silence||modifier==ModifierId
                .Bind?190u:130u;
            if(age>600)
            {
                _failure="Matrix case timeout "+_stage;
                return true;
            }
            if(age<wait||state.combat.phase!=CastPhase.Ready)return true;
            int pulses=(int)unchecked(verified.pulses-_pulses);
            int expected=ability==AbilityId.Channel?pulses*CombatContract.Get(ability).damage:CombatContract.Get(ability).damage;
            if(modifier==ModifierId.DamageOverTime)expected+=CombatContract.DotDamage*3;
            if(overlap)expected+=CombatContract.Get(secondary).damage;
            int damage=(int)unchecked(target.damageReceived-_received);
            bool once=verified.accepted.Get(ability)==_before+1&&(!overlap||verified.accepted.Get(secondary)==_secondaryBefore+1);
            bool changed=verified.selectedModifier==(overlap?ModifierId.Stun:ModifierId.None);
            bool pass=once&&damage==expected&&_seen&&!_unexpected&&changed&&(!overlap||_secondarySeen&&_secondarySent)&&(ability!=AbilityId.Channel||pulses>=1&&
                pulses<=7);
            Cases.Add(new Case{index=_stage,ability=ability+(overlap?" + "+secondary:""),modifier=modifier.ToString(),damage=damage,expected=expected,
                pulses=pulses,statusSeen=_seen,secondaryStatusSeen=_secondarySeen,selectionChanged=changed,unexpectedStatus=_unexpected,passed=pass});
            if(!pass)
            {
                _failure=$"Matrix case{_stage} {ability}/{modifier}: damage{damage}/{expected},once={once},status={_seen}/{_secondarySeen}";
                return true;
            }
            _stage++;
            _sent=false;
            return true;
        }
        public static Report Snapshot()=>new Report{complete=Complete,stage=_stage,preparationDamage=_prepDamage,preparationCasts=_prepCasts,failure=_failure,
            cases=Cases.ToArray()};
    }
}
#endif
