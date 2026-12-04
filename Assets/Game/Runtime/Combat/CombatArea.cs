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
            if(isActiveAndEnabled)CombatShotWorld.Bind(this,currentState);
        }
        public ICombatNetwork Network => CombatNetwork.For(this);
        public bool Stepped(ICombatNetwork m)=>Network==m&&(m.IsServer||m.IsVerified||isOwner);
        void OnEnable()
        {
            if(!Instances.Contains(this))Instances.Add(this);
            CombatShotWorld.Bind(this,currentState);
        }
        void OnDisable()
        {
            Instances.Remove(this);
            CombatShotWorld.Unbind(this,ref currentState);
        }
        protected override void Simulate(ref Data state,float delta){}
        public CombatShape Shape => ShapeOf(currentState,transform.position);
        public static CombatShape ShapeOf(in Data s,Vector3 position)
        {
            var d=AbilityDefinitions.AreaDefinition(s.definition);
            return d.Area==AreaMode.Ring?CombatShape.Ring(position+Vector3.up,Mathf.Max(0,s.previousRadius-.25f),s.radius+.25f,d.areaHeight):
                AbilityDefinitions.AreaShape(d,position);
        }
        public void Step(CombatWorld world,ulong tick)
        {
            CombatShotWorld.Load(this,currentState);
            StepEntity(world,tick);
            CombatShotWorld.Store(this,ref currentState);
        }
        void StepEntity(CombatWorld world,ulong tick)
        {
            ref var s=ref CombatShotWorld.Area(this);
            if(!s.initialized)return;
            var source=world.FindActor(s.source.id);
            var definition=AbilityDefinitions.AreaDefinition(s.definition);
            if(!source||!s.CanContinue(source.Key,source.State.Alive))
            {
                s.initialized=false;
                world.Delete(this);
                return;
            }
            if(s.stepped&&tick<=s.lastStepTick)return;
            if(definition.Area==AreaMode.Sustained&&
                (source.State.phase!=CastPhase.Channel||source.State.activations!=s.activation||source.State.definition!=s.definition))
            {
                s.initialized=false;
                world.Delete(this);
                return;
            }
            if(definition.Area==AreaMode.Sustained&&definition.followSpeed>0)
            {
                var next=Vector3.MoveTowards(transform.position,source.State.aim,definition.followSpeed/ControllerContract.TickRate);
                if(AbilitySimulation.ValidPlacement(source.transform.position,next,definition.spec.range))
                    transform.position=next;
            }
            if(definition.Area==AreaMode.Trap&&!s.triggered&&tick>=s.nextPulse&&tick<s.expires)
            {
                s.nextPulse=tick+(ulong)definition.spec.pulse;
                if(world.AreaTrigger(source,transform.position+Vector3.up,out var failure))
                {
                    s.triggered=true;
                    s.detonate=tick+6;
                }
                if(failure!=CombatFailure.None)
                {
                    s.initialized=false;
                    world.Trace(source,s.activation,definition.spec.id,ShapeOf(s,transform.position),default,failure,sourceKey:s.source,
                        definition:s.definition);
                    world.Delete(this);
                    return;
                }
            }
            bool emit=s.Advance(tick);
            if(emit&&definition.Area==AreaMode.Sustained)
            {
                if(source.State.mana<definition.spec.cost)
                {
                    AbilitySimulation.Cancel(ref source.State,tick);
                    AbilitySimulation.Reject(ref source.State,CombatFailure.Resource);
                    s.initialized=false;
                    world.Delete(this);
                    return;
                }
                source.State.mana-=definition.spec.cost;
                source.State.pulses++;
            }
            if(emit&&!world.OverlapAttackLedger(source,s.source,s.activation,definition.spec.id,ShapeOf(s,transform.position),definition.spec.damage,0,
                definition.Area==AreaMode.Ring,ref s.victims,s.modifier,s.pulse,s.definition))
                s.initialized=false;
            if(!s.initialized)world.Delete(this);
        }
        public void Abort(CombatWorld world)
        {
            if(!CombatShotWorld.IsBound(this))return;
            CombatShotWorld.Load(this,currentState);
            ref var s=ref CombatShotWorld.Area(this);
            if(s.initialized)
            {
                s.initialized=false;
                world.Delete(this);
            }
            CombatShotWorld.Store(this,ref currentState);
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void ResetRegistry()=>Instances.Clear();
    }
}
