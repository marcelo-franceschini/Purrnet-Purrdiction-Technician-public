using PurrNet;
using PurrNet.Modules;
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
        void Awake()
        {
            _motor=GetComponent<CapsuleMotor>();
            _actor=GetComponent<CombatActor>();
        }
        void Update()
        {
            if(!_motor||!_motor.isOwner||!TryGetTickModule(out var network,out var ticks))return;
            _clockFrame=Time.frameCount;
            _recoveryFrame=InputCaptureClock.ExceedsCatchUpBudget(Time.unscaledTimeAsDouble,ticks.lastTickTime,IntervalSeconds(ticks),network.maxTicksPerFrame)?
                Time.frameCount:-1;
        }
        public bool FreshCaptureReady
        {
            get
            {
                if(!_motor||_clockFrame!=Time.frameCount||_recoveryFrame==Time.frameCount)return false;
                return TryGetTickModule(out _,out var ticks)&&InputCaptureClock.IsLiveSlot(Time.unscaledTimeAsDouble,ticks.lastTickTime,IntervalSeconds(ticks));
            }
        }
        void LateUpdate()
        {
            // Every Update, including PredictionManager's reconciliation at1000,
            // has finished. Recover skipped ticks or initialize a newly owned reader.
            if(!_motor||!_motor.isOwner||(_recoveryFrame!=Time.frameCount&&_clockFrame==Time.frameCount))return;
            _clockFrame=Time.frameCount;
            _recoveryFrame=-1;
            Capture(_motor.Snapshot);
        }
        public void RequestWeapon(AbilityId id)=>_combat.RequestWeapon(id);
        public void RequestDefinition(AbilityDefinitionId id)=>_combat.RequestDefinition(id);
        public void RequestModifier(ModifierId id)=>_combat.RequestModifier(id);
#if UNITY_EDITOR
        public CombatInputCapture.CaptureDiagnostics CombatDiagnostics => _combat.Diagnostics;
#endif
        void Seed(in CapsuleMotor.MoveState state)
        {
            if (_seeded) return;
            _jump = state.jumpConsumed;
            _dash = state.dashConsumed;
            _seeded = true;
        }
        public void Capture(in CapsuleMotor.MoveState state)
        {
            if(_captureFrame==Time.frameCount||!FreshCaptureReady)return;
            _captureFrame=Time.frameCount;
            Seed(state);
            var (actorId,ownerId,localTick)=CombatContext();
            _combat.Capture(state.combat,localTick,actorId,ownerId);
            if (!TryGetKeyboard(out var k)) return;
            if (k.spaceKey.wasPressedThisFrame) _jump = unchecked(_jump + 1);
            if (k.leftCtrlKey.wasPressedThisFrame || k.rightCtrlKey.wasPressedThisFrame) _dash = unchecked(_dash + 1);
        }
        public CapsuleMotor.MoveInput Read(in CapsuleMotor.MoveState state)
        {
            Capture(state);
            Seed(state);
            var input = new CapsuleMotor.MoveInput { hasSample = true, jumpSequence = _jump, dashSequence = _dash };
            var (actorId,ownerId,localTick)=CombatContext();
            input.combat=_combat.Read(state.combat,localTick,actorId,ownerId);
#if CAPSULE_SMOKE_TESTS
            if (CapsuleSmokeAgent.TryRead(state, ref input)) return input;
#endif
#if !UNITY_SERVER
            if (LabBotWalker.TryRead(ref input)) return input;
#endif
            if (!TryGetKeyboard(out var k)) return input;
            var keys = new Vector2((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0),
                (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0));
            if (!_camera) _camera = GameCamera.Main;
            input.move = CapsuleMotor.CameraRelativeInput(keys, _camera ? _camera.transform.rotation : Quaternion.identity);
            input.run = k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;
            return input;
        }
        // The owner's actor and player ids plus the local tick that stamp every captured combat command.
        (uint actorId,ulong ownerId,ulong localTick) CombatContext()
        {
            if(!_motor)_motor=GetComponent<CapsuleMotor>();
            if(!_actor)_actor=GetComponent<CombatActor>();
            uint actorId=_actor?_actor.ObjectId:0;
            ulong ownerId=_motor&&_motor.owner.HasValue?_motor.owner.Value.id.value:0;
            return (actorId,ownerId,_motor&&_motor.predictionManager?_motor.predictionManager.localTick:0);
        }
        bool TryGetTickModule(out NetworkManager network,out TickManager ticks)
        {
            network=null;
            ticks=null;
            if(!_motor||!_motor.predictionManager)return false;
            network=_motor.predictionManager.networkManager;
            ticks=network?network.tickModule:null;
            return ticks!=null;
        }
        static double IntervalSeconds(TickManager ticks)=>ticks.tickDeltaDouble*ticks.tickPacingScale;
        // Keyboard input is only live while the window is focused and no UI element is capturing keys.
        static bool TryGetKeyboard(out Keyboard keyboard)
        {
            keyboard=Keyboard.current;
            return keyboard!=null&&Application.isFocused&&!LabUiInput.KeyboardBlocked;
        }
        public void ResetBinding()
        {
            _seeded = false;
            _camera = null;
            _captureFrame=_recoveryFrame=_clockFrame=-1;
            _combat.Reset();
        }
    }
}
