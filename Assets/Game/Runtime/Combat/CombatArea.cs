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
            public ulong detonate;
            public bool initialized;
            public bool Detonate(ulong tick)
            {
                if(!initialized||tick<detonate)return false;
                initialized=false;return true;
            }
            public void Dispose(){}
        }
        public static readonly List<CombatArea> Instances=new List<CombatArea>(CombatContract.MaxAreas);
        public Data Snapshot=>currentState;
        public void Initialize(Data data){if(!shouldSkipReplaySpawnInitialization)currentState=data;}
        public bool Stepped(PredictionManager m)=>predictionManager==m&&(m.isServer||m.isVerified||isOwner);
        void OnEnable(){if(!Instances.Contains(this))Instances.Add(this);}
        void OnDisable()=>Instances.Remove(this);
        protected override void Simulate(ref Data state,float delta){}
        public CombatShape Shape=>CombatShape.Box(transform.position+Vector3.up,CombatContract.Get(AbilityId.GroundBox).halfExtents,Quaternion.identity);
        public void Step(CombatWorld world,ulong tick)
        {
            if(!currentState.initialized)return;
            var source=world.FindActor(currentState.source.id);
            if(!source){currentState.initialized=false;world.Delete(this);return;}
            if(!currentState.Detonate(tick))return;
            world.OverlapAttack(source,currentState.source,currentState.activation,AbilityId.GroundBox,Shape,CombatContract.Get(AbilityId.GroundBox).damage,0,false,currentState.modifier);
            world.Delete(this);
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void ResetRegistry()=>Instances.Clear();
    }
}
