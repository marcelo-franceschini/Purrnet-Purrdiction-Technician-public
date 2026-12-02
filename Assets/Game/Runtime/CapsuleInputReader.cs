using UnityEngine;
using UnityEngine.InputSystem;
using CapsuleGame.Combat;

namespace CapsuleGame
{
    [DisallowMultipleComponent, DefaultExecutionOrder(-1100)]
    public sealed class CapsuleInputReader : MonoBehaviour
    {
        Camera _camera;
        uint _jump, _dash;
        bool _seeded;
        readonly CombatInputCapture _combat=new CombatInputCapture();
        CapsuleMotor _motor;
        CombatActor _actor;
        int _captureFrame=-1,_recoveryFrame=-1,_clockFrame=-1;
        void Awake(){_motor=GetComponent<CapsuleMotor>();_actor=GetComponent<CombatActor>();}
        void Update()
        {
            if(!_motor||!_motor.isOwner||!_motor.predictionManager)return;
            var network=_motor.predictionManager.networkManager;
            var ticks=network?network.tickModule:null;
            if(ticks==null)return;
            _clockFrame=Time.frameCount;
            double interval=ticks.tickDeltaDouble*ticks.tickPacingScale;
            _recoveryFrame=InputCaptureClock.ExceedsCatchUpBudget(Time.unscaledTimeAsDouble,ticks.lastTickTime,interval,network.maxTicksPerFrame)?Time.frameCount:-1;
        }
        public bool FreshCaptureReady
        {
            get
            {
                if(!_motor||!_motor.predictionManager||_clockFrame!=Time.frameCount||_recoveryFrame==Time.frameCount)return false;
                var network=_motor.predictionManager.networkManager;
                var ticks=network?network.tickModule:null;
                return ticks!=null&&InputCaptureClock.IsLiveSlot(Time.unscaledTimeAsDouble,ticks.lastTickTime,ticks.tickDeltaDouble*ticks.tickPacingScale);
            }
        }
        void LateUpdate()
        {
            // Every Update, including PredictionManager's reconciliation at1000,
            // has finished. Recover skipped ticks or initialize a newly owned reader.
            if(!_motor||!_motor.isOwner||(_recoveryFrame!=Time.frameCount&&_clockFrame==Time.frameCount))return;
            _clockFrame=Time.frameCount;_recoveryFrame=-1;Capture(_motor.Snapshot);
        }
        public void RequestWeapon(AbilityId id)=>_combat.RequestWeapon(id);
        public void RequestModifier(ModifierId id)=>_combat.RequestModifier(id);
        void Seed(in CapsuleMotor.MoveState state)
        {
            if (_seeded) return;
            _jump = state.jumpConsumed; _dash = state.dashConsumed; _seeded = true;
        }
        public void Capture(in CapsuleMotor.MoveState state)
        {
            if(_captureFrame==Time.frameCount||!FreshCaptureReady)return;
            _captureFrame=Time.frameCount;
            Seed(state);
            if(!_motor)_motor=GetComponent<CapsuleMotor>();
            if(!_actor)_actor=GetComponent<CombatActor>();
            uint actorId=_actor?_actor.ObjectId:0;
            ulong ownerId=_motor&&_motor.owner.HasValue?_motor.owner.Value.id.value:0;
            _combat.Capture(state.combat,_motor&&_motor.predictionManager?_motor.predictionManager.localTick:0,actorId,ownerId);
            var k = Keyboard.current;
            if (k == null || !Application.isFocused || LabUiInput.KeyboardBlocked) return;
            if (k.spaceKey.wasPressedThisFrame) _jump = unchecked(_jump + 1);
            if (k.leftCtrlKey.wasPressedThisFrame || k.rightCtrlKey.wasPressedThisFrame) _dash = unchecked(_dash + 1);
        }
        public CapsuleMotor.MoveInput Read(in CapsuleMotor.MoveState state)
        {
            Capture(state);
            Seed(state);
            var input = new CapsuleMotor.MoveInput { hasSample = true, jumpSequence = _jump, dashSequence = _dash };
            if(!_motor)_motor=GetComponent<CapsuleMotor>();
            if(!_actor)_actor=GetComponent<CombatActor>();
            uint actorId=_actor?_actor.ObjectId:0;
            ulong ownerId=_motor&&_motor.owner.HasValue?_motor.owner.Value.id.value:0;
            input.combat=_combat.Read(state.combat,_motor&&_motor.predictionManager?_motor.predictionManager.localTick:0,actorId,ownerId);
#if CAPSULE_SMOKE_TESTS
            if (CapsuleSmokeAgent.TryRead(state, ref input)) return input;
#endif
            var k = Keyboard.current;
            if (k == null || !Application.isFocused || LabUiInput.KeyboardBlocked) return input;
            var keys = new Vector2((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0),
                (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0));
            if (!_camera) _camera = Camera.main;
            input.move = CapsuleMotor.CameraRelativeInput(keys, _camera ? _camera.transform.rotation : Quaternion.identity);
            input.run = k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;
            return input;
        }
        public void ResetBinding() { _seeded = false; _camera = null; _captureFrame=_recoveryFrame=_clockFrame=-1; _combat.Reset(); }
    }
}
