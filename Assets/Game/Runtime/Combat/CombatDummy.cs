using PurrNet.Packing;
using PurrNet.Prediction;
using Unity.Entities;
using UnityEngine;

namespace CapsuleGame.Combat
{
    [RequireComponent(typeof(PredictedTransform),typeof(CombatActor),typeof(CharacterController))]
    public sealed class CombatDummy : PredictedIdentity<CombatDummy.Data>
    {
        public struct Data : IPredictedData<Data>, IDuplicate<Data>, IComponentData
        {
            public CapsuleMotor.MoveState motion;
            public Vector3 home;
            public bool movingRight;
            public Data Duplicate()=>this;
            public void Dispose(){}
        }
        [SerializeField] bool moving;
        public bool Moving=>moving;
        CharacterController _capsule;
        CombatActor _actor;
        Entity _dummy;
        void Awake()
        {
            _capsule=GetComponent<CharacterController>();
            _actor=GetComponent<CombatActor>();
            ControllerContract.ValidateCapsule(_capsule,ControllerContract.WorldMask);
        }
        protected override Data GetInitialState()=>new Data {motion=new CapsuleMotor.MoveState {combat=CombatState.Initial(),spawn=transform.position,
            facing=Vector3.right},home=transform.position,movingRight=true};
        // PurrNet calls this once per identity and tick. The step runs in CombatDummyStepSystem on this
        // dummy's ECS entity; the predicted state goes in and comes back out, so rollback sees the same values.
        protected override void Simulate(ref Data state,float delta)
        {
            if(!CombatDummyWorld.Exists(_dummy))_dummy=CombatDummyWorld.Create(this);
            CombatDummyWorld.Step(_dummy,ref state,delta,CombatNetwork.For(this).LocalTickInContext);
        }
        internal void StepSimulation(ref Data state,float delta,ulong tick)
        {
            ref var combat=ref state.motion.combat;
            AbilitySimulation.Begin(ref combat,default,true,tick,transform.position,false,false,false,0);
            if(AbilitySimulation.Respawn(ref combat,tick))
            {
                _capsule.enabled=false;
                transform.position=state.home;
                _capsule.enabled=true;
                state.motion.vertical=0;
                state.motion.recoverySequence++;
            }
            if(transform.position.x>=state.home.x+2)state.movingRight=false;
            if(transform.position.x<=state.home.x-2)state.movingRight=true;
            var input=new CapsuleMotor.MoveInput {hasSample=true,move=moving?new Vector2(state.movingRight?1:-1,0):Vector2.zero};
            var constraint=AbilitySimulation.Movement(combat,tick);
            constraint.speedScale*=.3f;
            uint recovery=state.motion.recoverySequence;
            CapsuleSimulation.Step(_capsule,input,ref state.motion,delta,ControllerContract.WorldMask,constraint);
            combat.external=Vector3.MoveTowards(combat.external,Vector3.zero,CombatContract.KnockDecay*delta);
            if(state.motion.recoverySequence!=recovery)
            {
                AbilitySimulation.Cancel(ref combat,tick,false);
                combat.external=Vector3.zero;
            }
            if(_actor&&CombatWorld.Current)CombatWorld.Current.SpawnPending(_actor);
        }
        protected override void Destroyed()=>CombatDummyWorld.Destroy(ref _dummy);
        protected override Data Interpolate(Data from,Data to,float t)=>to;
    }
}
