using System.Collections.Generic;
using PurrNet.Prediction;
using UnityEngine;

namespace CapsuleGame.Combat
{
    [RequireComponent(typeof(PredictedTransform))]
    public sealed class CombatArea : PredictedIdentity<CombatArea.Data>
    {
        public struct Data : IPredictedData<Data>
        {
            public ActorKey source;
            public uint activation;
            public ModifierId modifier;
            public AbilityDefinitionId definition;
            public ulong detonate;
            public ulong activated,expires,nextPulse,lastStepTick;
            public uint pulse;
            public bool stepped;
            public bool triggered;
            public float radius,previousRadius;
            public VictimSet victims;
            public bool initialized;
            public bool Detonate(ulong tick)
            {
                if(!initialized||tick<detonate)return false;
                initialized=false;
                return true;
            }
            public void Dispose(){}
            public bool CanContinue(ActorKey currentSource,bool alive)
            {
                var d=AbilityDefinitions.AreaDefinition(definition);
                return currentSource.id==source.id&&(!d.IsExample||alive&&currentSource.life==source.life);
            }
            public static Data Create(ActorKey source,uint activation,ModifierId modifier,AbilityDefinitionId key,ulong tick)
            {
                var d=AbilityDefinitions.AreaDefinition(key);
                ulong active=tick+(ulong)(d.Area==AreaMode.Burst?d.spec.duration:d.warningTicks);
                return new Data {source=source,activation=activation,modifier=modifier,definition=key,initialized=true,
                    activated=active,detonate=active,expires=d.Area==AreaMode.Trap?tick+(ulong)d.spec.duration:active+(ulong)(d.Area==AreaMode.Burst?0:d.spec
                        .duration),
                    nextPulse=active+(ulong)(d.Area==AreaMode.Periodic||d.Area==AreaMode.Sustained?d.spec.pulse:0),radius=1,previousRadius=1};
            }
            public bool Advance(ulong tick)
            {
                if(!initialized||stepped&&tick<=lastStepTick)return false;
                stepped=true;
                lastStepTick=tick;
                var d=AbilityDefinitions.AreaDefinition(definition);
                if(d.Area==AreaMode.Burst)return Detonate(tick);
                if(d.Area==AreaMode.Trap)
                {
                    if(tick>=expires)
                    {
                        initialized=false;
                        return false;
                    }
                    return triggered&&Detonate(tick);
                }
                if(tick>expires)
                {
                    initialized=false;
                    return false;
                }
                if(d.Area==AreaMode.Ring)
                {
                    if(tick<activated)return false;
                    previousRadius=radius;
                    radius=Mathf.Lerp(1,d.spec.radius,Mathf.Clamp01((tick-activated)/(float)d.spec.duration));
                    if(tick==expires)initialized=false;
                    return true;
                }
                if(tick<nextPulse)return false;
                pulse++;
                nextPulse+=(ulong)d.spec.pulse;
                if(nextPulse>expires)initialized=false;
                return true;
            }
        }
        public static readonly List<CombatArea> Instances=new List<CombatArea>(CombatContract.MaxAreas);
        public Data Snapshot=>currentState;
        public void Initialize(Data data)
        {
            if(!shouldSkipReplaySpawnInitialization)currentState=data;
        }
        public ICombatNetwork Network => CombatNetwork.For(this);
        public bool Stepped(ICombatNetwork m)=>Network==m&&(m.IsServer||m.IsVerified||isOwner);
        void OnEnable()
        {
            if(!Instances.Contains(this))Instances.Add(this);
        }
        void OnDisable()=>Instances.Remove(this);
        protected override void Simulate(ref Data state,float delta){}
        public CombatShape Shape
        {
            get
            {
                var d=AbilityDefinitions.AreaDefinition(currentState.definition);
                return d.Area==AreaMode.Ring?CombatShape.Ring(transform.position+Vector3.up,Mathf.Max(0,currentState.previousRadius-.25f),currentState
                    .radius+.25f,d.areaHeight):AbilityDefinitions.AreaShape(d,transform.position);
            }
        }
        public void Step(CombatWorld world,ulong tick)
        {
            if(!currentState.initialized)return;
            var source=world.FindActor(currentState.source.id);
            var definition=AbilityDefinitions.AreaDefinition(currentState.definition);
            if(!source||!currentState.CanContinue(source.Key,source.State.Alive))
            {
                currentState.initialized=false;
                world.Delete(this);
                return;
            }
            if(currentState.stepped&&tick<=currentState.lastStepTick)return;
            if(definition.Area==AreaMode.Sustained&&
                (source.State.phase!=CastPhase.Channel||source.State.activations!=currentState.activation||source.State.definition!=currentState.definition))
            {
                currentState.initialized=false;
                world.Delete(this);
                return;
            }
            if(definition.Area==AreaMode.Sustained&&definition.followSpeed>0)
            {
                var next=Vector3.MoveTowards(transform.position,source.State.aim,definition.followSpeed/ControllerContract.TickRate);
                if(AbilitySimulation.ValidPlacement(source.transform.position,next,definition.spec.range))
                    transform.position=next;
            }
            if(definition.Area==AreaMode.Trap&&!currentState.triggered&&tick>=currentState.nextPulse&&tick<currentState.expires)
            {
                currentState.nextPulse=tick+(ulong)definition.spec.pulse;
                if(world.AreaTrigger(source,transform.position+Vector3.up,out var failure))
                {
                    currentState.triggered=true;
                    currentState.detonate=tick+6;
                }
                if(failure!=CombatFailure.None)
                {
                    currentState.initialized=false;
                    world.Trace(source,currentState.activation,definition.spec.id,Shape,default,failure,sourceKey:currentState.source,definition:currentState
                        .definition);
                    world.Delete(this);
                    return;
                }
            }
            bool emit=currentState.Advance(tick);
            if(emit&&definition.Area==AreaMode.Sustained)
            {
                if(source.State.mana<definition.spec.cost)
                {
                    AbilitySimulation.Cancel(ref source.State,tick);
                    AbilitySimulation.Reject(ref source.State,CombatFailure.Resource);
                    currentState.initialized=false;
                    world.Delete(this);
                    return;
                }
                source.State.mana-=definition.spec.cost;
                source.State.pulses++;
            }
            if(emit&&!world.OverlapAttackLedger(source,currentState.source,currentState.activation,definition.spec.id,Shape,definition.spec.damage,0,
                definition.Area==AreaMode.Ring,ref currentState.victims,currentState.modifier,currentState.pulse,currentState.definition))
                currentState.initialized=false;
            if(!currentState.initialized)world.Delete(this);
        }
        public void Abort(CombatWorld world)
        {
            if(currentState.initialized)
            {
                currentState.initialized=false;
                world.Delete(this);
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void ResetRegistry()=>Instances.Clear();
    }
}
