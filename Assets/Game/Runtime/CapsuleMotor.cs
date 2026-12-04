using PurrNet.Prediction;
using Unity.Entities;
using UnityEngine;
using CapsuleGame.Combat;

namespace CapsuleGame
{
    [RequireComponent(typeof(CharacterController), typeof(PredictedTransform), typeof(CapsuleInputReader))]
    [DisallowMultipleComponent]
    public sealed class CapsuleMotor : PredictedIdentity<CapsuleMotor.MoveInput, CapsuleMotor.MoveState>
    {
        public const float WalkSpeed = ControllerContract.Walk, RunSpeed = ControllerContract.Run, DashSpeed = ControllerContract.Dash;
        public const float DashDuration = ControllerContract.DashDuration, DashCooldown = ControllerContract.DashCooldown;
        public const float Gravity = ControllerContract.Gravity, JumpHeight = ControllerContract.JumpHeight, MaxFallSpeed = ControllerContract.MaxFallSpeed;
        [SerializeField] LayerMask worldLayers = 1;
        public struct MoveInput : IPredictedData
        {
            public Vector2 move;
            public bool hasSample, run;
            public uint jumpSequence, dashSequence;
            public CombatInput combat;
            public void Dispose() { }
        }
        public struct MoveState : IPredictedData<MoveState>, IComponentData
        {
            public Vector3 velocity, facing, dashDirection, spawn;
            public float vertical, cooldown, dashLeft, coyote, jumpBuffer, detach;
            public bool grounded, sliding;
            public uint jumpConsumed, dashConsumed, recoverySequence, jumpActivations, dashActivations;
            public Vector2 fallbackMove;
            public bool fallbackRun;
            public float missingTime;
            public CombatState combat;
            public void Dispose() { }
        }
        CharacterController _capsule;
        CapsuleInputReader _input;
        CapsulePawnView _view;
        CombatActor _actor;
        Entity _pawn;
        public MoveState Snapshot => currentState;
        public float HorizontalSpeed => new Vector2(currentState.velocity.x, currentState.velocity.z).magnitude;
        public static CapsuleMotor Local => CapsulePawnView.Local;
        public int WorldMask => worldLayers;
        void Awake()
        {
            _capsule = GetComponent<CharacterController>();
            _input = GetComponent<CapsuleInputReader>();
            _view = GetComponent<CapsulePawnView>();
            _actor = GetComponent<CombatActor>();
            ControllerContract.ValidateCapsule(_capsule, worldLayers);
            // Missing samples must reach our bounded, rollback-aware fallback path.
            extrapolateInput = false;
        }
        protected override MoveState GetInitialState()
        {
            var combat = CombatState.Initial(true);
            if (AbilityDefinitions.ExamplesEnabled) combat.equippedDefinition = AbilityDefinitionId.ArcaneBolt;
            return new MoveState { spawn = transform.position, facing = Vector3.forward, combat = combat };
        }
        protected override MoveState Interpolate(MoveState from, MoveState to, float t) => to;
        protected override void UpdateInput(ref MoveInput input) => _input.Capture(currentState);
        protected override void GetFinalInput(ref MoveInput input)
        {
            input = _input.Read(currentState);
#if CAPSULE_SMOKE_TESTS
            // Smoke-only server bots (LabServerBots) drive scripted input; never compiled into release builds.
            if (LabServerBots.IsBot(this))
            {
                LabServerBots.Observe(this, predictionManager.localTick, _actor ? _actor.ObjectId : 0);
                LabServerBots.Drive(predictionManager.localTick, _actor ? _actor.ObjectId : 0, ref input);
            }
#endif
#if CAPSULE_SMOKE_TESTS || CAPSULE_COMBAT_DIAGNOSTICS
            InputPipelineJournal.Commands(1, _actor ? _actor.ObjectId : 0, input, predictionManager.localTick,
                owner: owner?.id.value ?? 0);
#endif
        }
        protected override void SanitizeInput(ref MoveInput input)
        {
#if CAPSULE_SMOKE_TESTS
            if(predictionManager&&predictionManager.isServer)AuthorityIngressAudit.Observe(_actor?_actor.ObjectId:0,input);
#endif
#if CAPSULE_SMOKE_TESTS || CAPSULE_COMBAT_DIAGNOSTICS
            if (predictionManager && predictionManager.isServer)
                InputPipelineJournal.Commands(8, _actor ? _actor.ObjectId : 0, input, predictionManager.localTickInContext,
                    owner: owner?.id.value ?? 0, simulationTick: predictionManager.localTickInContext);
#endif
            input=Validate(input);
        }
        protected override void ModifyExtrapolatedInput(ref MoveInput input) => input = default;
        // PurrNet calls this once per identity and tick. The step itself runs in CapsulePawnStepSystem, on the
        // pawn's ECS entity; the predicted state goes in and comes back out, so rollback sees the same values.
        protected override void Simulate(MoveInput input, ref MoveState state, float dt)
        {
            if (!CapsulePawnWorld.Exists(_pawn)) _pawn = CapsulePawnWorld.Create(this);
            CapsulePawnWorld.Step(_pawn, input, ref state, dt, predictionManager.localTickInContext, lagCompensationTick,
                _actor ? _actor.ObjectId : 0);
        }

        internal void StepMovement(MoveInput input, ref MoveState state, float dt, ulong tick, double lagTick, uint actorId)
        {
            bool Edge(uint value,uint consumed)=>input.hasSample&&CapsuleSimulation.IsFreshAction(value,consumed);
            // A bound capsule (CombatState.bindUntil) cannot start a jump or a dash until the bind expires.
            bool bound=tick<state.combat.bindUntil;
            AbilitySimulation.Begin(ref state.combat,input.combat,input.hasSample,tick,transform.position,
                !bound&&Edge(input.jumpSequence,state.jumpConsumed),!bound&&Edge(input.dashSequence,state.dashConsumed),
                !bound&&state.dashLeft>0,lagTick,actorId);
            if(AbilitySimulation.Respawn(ref state.combat,tick))
            {
                _capsule.enabled=false;
                transform.position=state.spawn;
                _capsule.enabled=true;
                state.vertical=state.dashLeft=state.coyote=state.jumpBuffer=state.detach=0;
                state.fallbackMove=default;
                state.fallbackRun=false;
                state.grounded=false;
                state.recoverySequence++;
            }
            uint recovery=state.recoverySequence;
            CapsuleSimulation.Step(_capsule,input,ref state,dt,worldLayers,AbilitySimulation.Movement(state.combat,tick));
            state.combat.external=Vector3.MoveTowards(state.combat.external,Vector3.zero,CombatContract.KnockDecay*dt);
            if(state.recoverySequence!=recovery)
            {
                AbilitySimulation.Cancel(ref state.combat,tick,false);
                state.combat.external=Vector3.zero;
            }
            // Creation stays in this identity's native spawn-creator scope. Queries/effects
            // still wait for the world's late pass, after every actor has moved.
            if(_actor&&CombatWorld.Current)CombatWorld.Current.SpawnPending(_actor);
        }
        protected override void LateUpdateView(MoveState view, MoveState? verified)
        {
            if (_view) _view.Render(isOwner, view, verified);
        }
        protected override void Destroyed()
        {
            CapsulePawnWorld.Destroy(ref _pawn);
            if (_view) _view.Release();
        }

        public static Vector2 CameraRelativeInput(Vector2 keys, Quaternion cameraRotation)
        {
            keys = Vector2.ClampMagnitude(keys, 1);
            var forward = cameraRotation * Vector3.forward;
            forward.y = 0;
            forward = forward.sqrMagnitude > .0001f ? forward.normalized : Vector3.forward;
            var world = new Vector3(forward.z, 0, -forward.x) * keys.x + forward * keys.y;
            return new Vector2(world.x, world.z);
        }
        public static MoveInput Validate(MoveInput input)
        {
            if (!input.hasSample) return default;
            if (!float.IsFinite(input.move.x) || !float.IsFinite(input.move.y)) input.move = Vector2.zero;
            // Normalize large finite values without overflowing their squared magnitude.
            float largest = Mathf.Max(Mathf.Abs(input.move.x), Mathf.Abs(input.move.y));
            if (largest > 1) input.move = (input.move / largest).normalized;
            else input.move = Vector2.ClampMagnitude(input.move, 1);
            input.combat=CombatInput.Sanitize(input.combat);
            return input;
        }
    }
}
