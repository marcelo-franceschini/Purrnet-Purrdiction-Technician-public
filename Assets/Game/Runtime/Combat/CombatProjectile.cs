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
            public uint activation;
            public AbilityId ability;
            public ModifierId modifier;
            public Vector3 direction;
            public int damage,left;
            public float travelled;
            public bool initialized,fullCharge;
            public bool stepped;
            public ulong lastStepTick;
            public bool BeginTick(ulong tick)
            {
                if(!initialized||stepped&&tick<=lastStepTick)return false;
                stepped=true;lastStepTick=tick;return true;
            }
            public void Dispose(){}
        }
        public static readonly List<CombatProjectile> Instances=new List<CombatProjectile>(CombatContract.MaxBolts);
        public Data Snapshot=>currentState;
        public void Initialize(Data data){if(!shouldSkipReplaySpawnInitialization)currentState=data;}
        public bool Stepped(PredictionManager m)=>predictionManager==m&&(m.isServer||m.isVerified||isOwner);
        void OnEnable(){if(!Instances.Contains(this))Instances.Add(this);}
        void OnDisable()=>Instances.Remove(this);
        protected override void Simulate(ref Data state,float delta){} // Only the world late pass advances shots.
        public void Step(CombatWorld world,float delta)
        {
            ref var s=ref currentState;if(!s.BeginTick(predictionManager.localTickInContext))return;
            var source=world.FindActor(s.source.id);
            if(!source){s.initialized=false;world.Delete(this);return;}
            var spec=CombatContract.Get(s.ability);
            float distance=Mathf.Min(spec.speed*delta,spec.range-s.travelled);
            if(s.left--<=0||distance<=.000001f){s.initialized=false;world.Delete(this);return;}
            var shape=CombatShape.Ray(transform.position,transform.position+s.direction*distance,spec.radius);
            int count=CombatQueries.Query(shape,source,predictionManager,-1,out var failure);
            if(failure!=CombatFailure.None)
            {s.initialized=false;world.Trace(source,s.activation,s.ability,shape,default,failure,sourceKey:s.source);world.Delete(this);return;}
            if(count>0)
            {
                var hit=CombatQueries.Contact(0);
                s.initialized=false;
                transform.position=shape.origin+s.direction*Mathf.Clamp(hit.distance,0,distance);
                world.Trace(source,s.activation,s.ability,shape,hit,CombatFailure.None,sourceKey:s.source);
                if(hit.actor)world.AddHit(source,s.source,s.activation,s.ability,hit.actor,s.damage,0,0,s.fullCharge?s.direction*CombatContract.KnockSpeed:Vector3.zero,s.modifier);
                world.Delete(this);
            }
            else
            {transform.position=shape.end;s.travelled+=distance;world.Trace(source,s.activation,s.ability,shape,default,CombatFailure.None,sourceKey:s.source);}
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void ResetRegistry()=>Instances.Clear();
    }
}
