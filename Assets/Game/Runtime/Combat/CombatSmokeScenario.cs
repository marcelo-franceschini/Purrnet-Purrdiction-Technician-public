#if CAPSULE_SMOKE_TESTS
using System;
using System.Linq;
using PurrNet;
using UnityEngine;

namespace CapsuleGame.Combat
{
    // Test intent producer only. It uses the same owner input upload, legality and collision path.
    public static class CombatSmokeScenario
    {
        [Serializable] public sealed class ActorReport
        {
            public string name,owner;
            public uint id,life,casts,pulses,hits,dealt,received,deaths,consumed,rejections;
            public int health,mana,shield;
            public Vector3 position;
            public AbilityTally accepted;
            public CastPhase phase;
            public AbilityId equipped;
            public CombatFailure lastFailure;
            public ModifierId selectedModifier,castModifier;
            public ulong slowUntil,stunUntil,silenceUntil,bindUntil,dotUntil,dotNextTick;
        }
        [Serializable] public sealed class Report
        {
            public bool enabled,complete,shieldObserved;
            public int stage;
            public string failure;
            public uint worldHits,overflows;
            public int bolts,areas,queryWork;
            public uint generatedSequence;
            public ulong requestedTick;
#if CAPSULE_COMBAT_DIAGNOSTICS
            public int serverRecords,predictedRecords,historicalServerRecords;
            public uint traceDrops;
#endif
            public ActorReport[] actors;
            public ModifierSmokeScenario.Report matrix;
            public uint duplicateHits;
        }
        static readonly AbilityId[] Sequence={AbilityId.Bolt,AbilityId.Ray,AbilityId.GroundBox,AbilityId.Channel,AbilityId.Charge,AbilityId.Strike};
        static int _stage;
        static ulong _began;
        static uint _sequence,_acceptedBefore;
        static bool _seeded,_sent,_released,_shieldObserved;
        static CombatActor _target;
        static string _failure;
        static ulong _lastStress;
        static double _readyAt;
        static ulong _requestedTick;
        static bool _stressApproved;
        public static bool Enabled=>CapsuleSmokeAgent.Argument("-capsuleCombat")=="1";
        public static bool Complete=>ModifierSmokeScenario.Enabled?ModifierSmokeScenario.Complete:_stage>=Sequence.Length;
        public static void Reset()
        {
            _stage=0;
            _began=_lastStress=_requestedTick=0;
            _readyAt=0;
            _sequence=0;
            _acceptedBefore=0;
            _seeded=_sent=_released=_shieldObserved=_stressApproved=false;
            _target=null;
            _failure=null;
            ModifierSmokeScenario.Reset();
        }
        public static bool Read(string role,CapsuleMotor.MoveState state,ref CapsuleMotor.MoveInput input)
        {
            if(!Enabled)return false;
            if(ModifierSmokeScenario.Enabled)return ModifierSmokeScenario.Read(role,state,ref input);
            input.hasSample=true;
            input.move=Vector2.zero;
            input.run=false;
            input.jumpSequence=state.jumpConsumed;
            input.dashSequence=state.dashConsumed;
            input.combat=default;
            var pawn=CapsuleMotor.Local;
            if(!pawn||!pawn.predictionManager||!state.combat.Alive)return true;
            ulong tick=pawn.predictionManager.localTick;
            if(!_seeded)
            {
                _sequence=state.combat.consumed;
                _seeded=true;
                _readyAt=Time.realtimeSinceStartupAsDouble+2;
            }
            // Exercise combat after the initial spawn/checkpoint and input lead have settled.
            // Startup starvation is observed separately; never retry a failed cast as a new one.
            if(Time.realtimeSinceStartupAsDouble<_readyAt)return true;
            if(CapsuleSmokeAgent.Argument("-capsuleCapacityLoad")=="1"&&role!="client1"&&role!="client2")_stage=Sequence.Length;
            if(state.combat.shield>0)_shieldObserved=true;
            if(Complete)
            {
                if(!_stressApproved)_stressApproved=System.IO.File.Exists(System.IO.Path.Combine(CapsuleSmokeAgent.Argument("-capsuleReports"),
                    "combat-soak.start"));
                if(_stressApproved&&(state.combat.equipped!=AbilityId.Bolt||state.combat.equippedDefinition!=AbilityDefinitionId.None))
                {
                    input.combat.count=1;
                    input.combat.a=Command(AbilityId.Bolt,state.combat.life,tick,default,TriggerKind.Equip);
                    return true;
                }
                if(_stressApproved&&float.TryParse(CapsuleSmokeAgent.Argument("-capsuleSoakSeconds"),out var seconds)&&seconds>0&&tick>=_lastStress+30&&state
                    .combat.phase==CastPhase.Ready)
                {
                    _lastStress=tick;
                    input.combat.count=1;
                    input.combat.a=Command(AbilityId.Bolt,state.combat.life,tick,pawn.transform.position+Vector3.back*10,TriggerKind.Press);
                }
                return true;
            }
            if(_failure!=null)return true;
            if(!_target)
            {
                var go=GameObject.Find(role=="client2"?"Near Target B":"Near Target A");
                if(go)_target=go.GetComponent<CombatActor>();
            }
            if(!_target||!_target.State.Alive)return true;
            AbilityId ability=Sequence[_stage];
            if(!_sent&&CombatContract.Primary(ability)&&(state.combat.equipped!=ability||state.combat.equippedDefinition!=AbilityDefinitionId.None))
            {
                input.combat.count=1;
                input.combat.a=Command(ability,state.combat.life,tick,default,TriggerKind.Equip);
                return true;
            }
            if(!_sent&&state.combat.phase!=CastPhase.Ready)return true;
            Vector3 target=_target.transform.position;
            input.combat.point=target;
            input.combat.validAim=true;
            if(ability==AbilityId.Strike&&!_sent)
            {
                Vector3 d=target-pawn.transform.position;
                d.y=0;
                if(d.magnitude>2)
                {
                    d.Normalize();
                    input.move=new Vector2(d.x,d.z);
                    input.run=true;
                    return true;
                }
            }
            if(!_sent)
            {
                _began=tick;
                _acceptedBefore=state.combat.accepted.Get(ability);
                _sent=true;
                input.combat.count=1;
                input.combat.a=Command(ability,state.combat.life,tick,target,TriggerKind.Press);
            }
            ulong age=tick>=_began?tick-_began:0;
            input.combat.channelHeld=ability==AbilityId.Channel&&age<42;
            input.combat.chargeHeld=ability==AbilityId.Charge&&age<60;
            if(ability==AbilityId.Charge&&age>=60&&!_released)
            {
                _released=true;
                input.combat.count=1;
                input.combat.a=Command(ability,state.combat.life,tick,target,TriggerKind.Release);
            }
            int wait=ability==AbilityId.Charge?100:ability==AbilityId.GroundBox?90:ability==AbilityId.Channel?90:70;
            if(age>600)
            {
                _failure="Scenario timed out at "+ability;
                return true;
            }
            if(age>=(ulong)wait&&state.combat.phase==CastPhase.Ready)
            {
                if(state.combat.accepted.Get(ability)!=_acceptedBefore+1)
                {
                    _failure=$"Activation was not accepted exactly once: {ability}, accepted={state.combat.accepted.Get(ability)}, before={_acceptedBefore}, consumed={state.combat.consumed}, request={_sequence}@{_requestedTick}, last={state.combat.lastFailure}, rejects={state.combat.rejections}";
                    return true;
                }
                _stage++;
                _sent=_released=false;
            }
            return true;
        }
        static CombatCommand Command(AbilityId ability,uint life,ulong tick,Vector3 point,TriggerKind trigger)
        {
            _requestedTick=tick;
            return new CombatCommand {sequence=unchecked(++_sequence),life=life,tick=tick,ability=ability,trigger=trigger,point=point,validAim=true};
        }
        public static Report Snapshot()
        {
            var world=CombatWorld.Current;
            var report=new Report {enabled=Enabled,complete=Complete,stage=ModifierSmokeScenario.Enabled?ModifierSmokeScenario.Stage:_stage,
                shieldObserved=ModifierSmokeScenario.Enabled?ModifierSmokeScenario.ShieldObserved:_shieldObserved,failure=ModifierSmokeScenario.Enabled?
                ModifierSmokeScenario.Failure:_failure,
                worldHits=world?world.HitCount:0,overflows=world?world.OverflowCount:0,
                bolts=CombatProjectile.Instances.Count,areas=CombatArea.Instances.Count,queryWork=world?world.LastQueryWork:0,
                generatedSequence=_sequence,requestedTick=_requestedTick,
                actors=CombatActor.Actors.Where(a=>a&&a.Manager&&a.State.initialized&&(!CombatLoadScenario.Enabled||a.Manager.isServer||a.Owned)).Select(a=>
                    new ActorReport
                {name=a.name,owner=a.Identity.owner.ToString(),id=a.ObjectId,life=a.State.life,casts=a.State.activations,pulses=a.State.pulses,
                    hits=a.State.hits,dealt=a.State.damageDealt,received=a.State.damageReceived,deaths=a.State.deaths,health=a.State.health,
                    mana=a.State.mana,shield=a.State.shield,accepted=a.State.accepted,phase=a.State.phase,position=a.transform.position,
                    consumed=a.State.consumed,rejections=a.State.rejections,lastFailure=a.State.lastFailure,equipped=a.State.equipped,
                    selectedModifier=a.State.selectedModifier,castModifier=a.State.castModifier,slowUntil=a.State.slowUntil,stunUntil=a.State.stunUntil,
                        silenceUntil=a.State.silenceUntil,bindUntil=a.State.bindUntil,dotUntil=a.State.dotUntil,dotNextTick=a.State.dotNextTick}).ToArray(),
                matrix=ModifierSmokeScenario.Snapshot(),duplicateHits=world?world.currentState.duplicateHits:0};
#if CAPSULE_COMBAT_DIAGNOSTICS
            for(int i=0;i<CombatTraceHub.Count;i++)
            {
                var r=CombatTraceHub.Newest(i);
                if(r.server)
                {
                    report.serverRecords++;
                    if(r.historical)report.historicalServerRecords++;
                }
                else report.predictedRecords++;
            }
            report.traceDrops=CombatTraceHub.Dropped;
#endif
            return report;
        }
    }
}
#endif
