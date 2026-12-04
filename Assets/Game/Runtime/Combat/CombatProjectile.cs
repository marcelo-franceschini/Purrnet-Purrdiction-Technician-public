using System.Collections.Generic;
using PurrNet.Prediction;
using UnityEngine;

namespace CapsuleGame.Combat
{
    [RequireComponent(typeof(PredictedTransform))]
    public sealed class CombatProjectile : PredictedIdentity<CombatProjectile.Data>
    {
        public struct Data : IPredictedData<Data>
        {
            public ActorKey source;
            public uint activation,pulse;
            public AbilityId ability;
            public AbilityDefinitionId definition;
            public ModifierId modifier;
            public Vector3 direction;
            public int damage,left;
            public float travelled;
            public bool initialized,fullCharge;
            public bool stepped;
            public ulong lastStepTick;
            public byte emission,pass,bounces;
            public ActorKey target;
            public bool targetAssigned,hasTarget;
            public Vector3 velocity;
            public VictimSet victims;
            public static Data Create(ActorKey source,uint activation,AbilityId family,AbilityDefinitionId key,
                ModifierId modifier,Vector3 direction,int damage,byte emission,Vector3 origin,Vector3 aim,uint pulse=0)
            {
                var d=AbilityDefinitions.Get(family,key);
                var data=new Data {source=source,activation=activation,ability=family,definition=key,modifier=modifier,
                    direction=direction,damage=damage,emission=emission,pulse=pulse,left=d.ProjectileLifetime,initialized=true,
                    fullCharge=family==AbilityId.Charge&&damage>=d.spec.damage};
                if(d.projectileMotion==ProjectileMotion.Ballistic)
                    data.velocity=BallisticVelocity(origin,aim,d.ProjectileLifetime/60f);
                return data;
            }
            public bool BeginReturn()
            {
                if(pass!=0)return false;
                pass=1;
                victims=default;
                return true;
            }
            public bool BeginTick(ulong tick)
            {
                if(!initialized||stepped&&tick<=lastStepTick)return false;
                stepped=true;
                lastStepTick=tick;
                return true;
            }
            public void Dispose(){}
        }
        public static readonly List<CombatProjectile> Instances=new List<CombatProjectile>(CombatContract.MaxBolts);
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
        protected override void Simulate(ref Data state,float delta){} // Only the world late pass advances shots.
        public static Vector3 EmissionDirection(Vector3 direction,AbilityDefinition definition,int emission)
        {
            float angle=definition.EmissionCount==1?0:(2f*emission/(definition.EmissionCount-1)-1)*definition.spreadDegrees;
            return Quaternion.AngleAxis(angle,Vector3.up)*direction;
        }
        public static Vector3 BallisticVelocity(Vector3 origin,Vector3 target,float seconds)
        {
            if(!float.IsFinite(seconds)||seconds<=0||!CombatContract.Finite(origin)||!CombatContract.Finite(target))
                throw new System.ArgumentOutOfRangeException(nameof(seconds));
            return (target-origin-Vector3.down*10*seconds*seconds)/seconds;
        }
        public static Vector3 BallisticPosition(Vector3 origin,Vector3 velocity,float seconds)
            =>origin+velocity*seconds+Vector3.down*10*seconds*seconds;
        public void Step(CombatWorld world,float delta)
        {
            CombatShotWorld.Load(this,currentState);
            StepEntity(world,delta);
            CombatShotWorld.Store(this,ref currentState);
        }
        void StepEntity(CombatWorld world,float delta)
        {
            ref var s=ref CombatShotWorld.Bolt(this);
            if(!s.BeginTick(Network.LocalTickInContext))return;
            var source=world.FindActor(s.source.id);
            if(!source)
            {
                s.initialized=false;
                world.Delete(this);
                return;
            }
            var d=AbilityDefinitions.Get(s.ability,s.definition);
            var spec=d.spec;
            if(!float.IsFinite(delta)||delta<=0||delta>.1f||!CombatContract.Finite(transform.position)||
                !CombatContract.Finite(s.direction)||!CombatContract.Finite(s.velocity)||!float.IsFinite(s.travelled)||s.travelled<0)
            {
                Fail(world,source,CombatFailure.Malformed);
                return;
            }
            if(s.left--<=0)
            {
                Finish(world,source,d,d.projectileMotion==ProjectileMotion.Ballistic);
                return;
            }
            if(d.projectileMotion==ProjectileMotion.Returning&&(!source.State.Alive||!source.Key.Same(s.source)))
            {
                Finish(world,source,d,false);
                return;
            }
            if(d.projectileMotion==ProjectileMotion.Homing)
            {
                if(!s.targetAssigned)
                {
                    s.target=world.HomingTarget(source,transform.position,s.direction,out var failure);
                    s.targetAssigned=true;
                    s.hasTarget=s.target.life!=0;
                    if(failure!=CombatFailure.None)
                    {
                        Fail(world,source,failure);
                        return;
                    }
                }
                if(s.hasTarget)
                {
                    var target=world.FindActor(s.target.id);
                    if(!target||!target.State.Alive||!target.Key.Same(s.target)||!CombatContract.CanTarget(source,target))s.hasTarget=false;
                    else
                    {
                        var desired=target.transform.position+Vector3.up-transform.position;
                        if(desired.sqrMagnitude>.000001f)s.direction=Vector3.RotateTowards(s.direction,desired.normalized,d.turnDegrees*Mathf.Deg2Rad*delta,0)
                            .normalized;
                    }
                }
            }
            Vector3 ballisticEnd=default;
            float remaining=spec.speed*delta;
            if(d.projectileMotion==ProjectileMotion.Ballistic)
            {
                ballisticEnd=BallisticPosition(transform.position,s.velocity,delta);
                s.velocity+=Vector3.down*20*delta;
                remaining=Vector3.Distance(transform.position,ballisticEnd);
                s.direction=(ballisticEnd-transform.position).normalized;
            }
            remaining=Mathf.Min(remaining,d.TravelLimit-s.travelled);
            if(remaining<=.000001f)
            {
                Finish(world,source,d,d.projectileMotion==ProjectileMotion.Ballistic);
                return;
            }
            for(int segment=0;segment<3&&remaining>.000001f;segment++)
            {
                if(d.projectileMotion==ProjectileMotion.Returning)
                {
                    if(s.pass==0&&s.travelled>=8-.00001f)s.BeginReturn();
                    if(s.pass==1)
                    {
                        Vector3 home=source.transform.position+Vector3.up-transform.position;
                        if(home.sqrMagnitude<=.25f)
                        {
                            Finish(world,source,d,false);
                            return;
                        }
                        s.direction=home.normalized;
                        remaining=Mathf.Min(remaining,home.magnitude);
                    }
                }
                float distance=remaining;
                if(d.projectileMotion==ProjectileMotion.Returning&&s.pass==0)distance=Mathf.Min(distance,8-s.travelled);
                var shape=CombatShape.Ray(transform.position,transform.position+s.direction*distance,spec.radius);
                CombatContact blocker;
                CombatFailure failure;
                if(d.projectileMotion==ProjectileMotion.Ballistic)
                {
                    int count=CombatQueries.Query(shape,source,Network,-1,out failure);
                    blocker=default;
                    for(int i=0;i<count;i++)if(CombatQueries.Contact(i).world)
                    {
                        blocker=CombatQueries.Contact(i);
                        break;
                    }
                }
                else world.SegmentAttack(source,s.source,s.activation,d,shape,s.damage,s.modifier,ref s.victims,
                    out blocker,out failure,pulse:s.pulse,emission:s.emission,pass:s.pass,knock:s.fullCharge?s.direction*CombatContract.KnockSpeed:
                        Vector3.zero);
                if(failure!=CombatFailure.None)
                {
                    Fail(world,source,failure);
                    return;
                }
                float moved=blocker.collider?Mathf.Clamp(blocker.distance,0,distance):distance;
                transform.position=shape.origin+s.direction*moved;
                s.travelled+=moved;
                remaining-=moved;
                if(blocker.collider)
                {
                    if(d.projectileMotion==ProjectileMotion.Ballistic)
                    {
                        Finish(world,source,d,true);
                        return;
                    }
                    if(blocker.world&&d.projectileMotion==ProjectileMotion.Ricochet&&s.bounces<2&&blocker.normal.sqrMagnitude>.5f&&moved>.00001f)
                    {
                        s.bounces++;
                        s.direction=Vector3.Reflect(s.direction,blocker.normal).normalized;
                        float separation=Mathf.Min(.002f,remaining);
                        transform.position+=blocker.normal*separation;
                        s.travelled+=separation;
                        remaining-=separation;
                        continue;
                    }
                    if(blocker.world&&d.projectileMotion==ProjectileMotion.Returning&&s.BeginReturn())
                    {
                        float separation=Mathf.Min(.002f,Mathf.Min(moved,remaining));
                        transform.position-=s.direction*separation;
                        s.travelled+=separation;
                        remaining-=separation;
                        continue;
                    }
                    Finish(world,source,d,false);
                    return;
                }
                if(d.projectileMotion==ProjectileMotion.Returning&&s.pass==0&&s.travelled>=8-.00001f)
                {
                    s.BeginReturn();
                    continue;
                }
                break;
            }
            if(s.left==0||s.travelled>=d.TravelLimit-.000001f)
                Finish(world,source,d,d.projectileMotion==ProjectileMotion.Ballistic);
        }
        void Fail(CombatWorld world,CombatActor source,CombatFailure failure)
        {
            ref var s=ref CombatShotWorld.Bolt(this);
            world.Trace(source,s.activation,s.ability,CombatShape.Ray(transform.position,transform.position),default,failure,
                sourceKey:s.source,definition:s.definition,pulse:s.pulse,emission:s.emission,pass:s.pass);
            s.initialized=false;
            world.Delete(this);
        }
        public void Abort(CombatWorld world)
        {
            if(!CombatShotWorld.IsBound(this))return;
            CombatShotWorld.Load(this,currentState);
            ref var s=ref CombatShotWorld.Bolt(this);
            if(s.initialized)
            {
                s.initialized=false;
                world.Delete(this);
            }
            CombatShotWorld.Store(this,ref currentState);
        }
        void Finish(CombatWorld world,CombatActor source,AbilityDefinition d,bool explode)
        {
            ref var s=ref CombatShotWorld.Bolt(this);
            if(!s.initialized)return;
            s.initialized=false;
            if(explode)world.OverlapAttack(source,s.source,s.activation,s.ability,CombatShape.Cylinder(transform.position,2,2),s.damage,0,false,s.modifier,
                pulse:s.pulse,definition:s.definition);
            world.Delete(this);
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void ResetRegistry()=>Instances.Clear();
    }
}
