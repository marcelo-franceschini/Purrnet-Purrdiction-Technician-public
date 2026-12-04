using System.Collections.Generic;
using PurrNet.Prediction;
using UnityEngine;

namespace CapsuleGame.Combat
{
    [DisallowMultipleComponent]
    public sealed class CombatActor : MonoBehaviour
    {
        public static readonly List<CombatActor> Actors=new List<CombatActor>(CombatContract.MaxActors);
        CapsuleMotor _motor;
        CombatDummy _dummy;
        public Hurtbox hurtbox { get; private set; }
        public PredictedIdentity Identity => _motor ? _motor : _dummy;
        public PredictionManager Manager => Identity ? Identity.predictionManager : null;
        public ICombatNetwork Network => CombatNetwork.For(Identity);
        public uint ObjectId => Identity ? Identity.id.objectId : 0;
        public ActorKey Key => new ActorKey {id=ObjectId,life=State.life};
        public bool IsPlayer => _motor;
        public bool Owned => Identity && Identity.isOwner;
        // Presentation must use acknowledged snapshots, not speculative damage.
        public CombatState? VerifiedTargetState => _dummy?_dummy.verifiedState?.motion.combat:null;
        public ref CombatState State
        {
            get
            {
                if(_motor) return ref _motor.currentState.combat;
                if(_dummy) return ref _dummy.currentState.motion.combat;
                throw new System.InvalidOperationException("Combat actor has no predicted simulation.");
            }
        }
        public void RefreshReferences()
        {
            _motor=GetComponent<CapsuleMotor>();
            _dummy=GetComponent<CombatDummy>();
            hurtbox=GetComponentInChildren<Hurtbox>(true);
        }
        void Awake()=>RefreshReferences();
        void OnEnable()
        {
            RefreshReferences();
            if(!Actors.Contains(this))Actors.Add(this);
        }
        void OnDisable()=>Actors.Remove(this);
        public bool Participates(ICombatNetwork world)=>Identity && Network==world && State.initialized;
        public bool Stepped(ICombatNetwork world)=>Participates(world)&&(world.IsServer||world.IsVerified||Owned);
        public bool HasVictim(ActorKey key)=>State.HasVictim(key);
        public bool AddVictim(ActorKey key)=>State.AddVictim(key);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRegistry()=>Actors.Clear();
    }
}
