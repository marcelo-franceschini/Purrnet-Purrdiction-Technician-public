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
        // Copy-in, the step over the working copy (CombatBoltRules), copy-out. CombatShotWorld runs this in objectId order.
        public void Step(CombatWorld world,float delta)
        {
            CombatShotWorld.Load(this,currentState);
            CombatBoltRules.Step(world,this,delta);
            CombatShotWorld.Store(this,ref currentState);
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
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void ResetRegistry()=>Instances.Clear();
    }
}
