using UnityEngine;
using UnityEngine.InputSystem;

namespace CapsuleGame.Combat
{
    // Hardware-only latch. Frozen commands are copied into the ordinary owner input history.
    public sealed class CombatInputCapture
    {
        readonly CombatCommandDelivery _delivery=new CombatCommandDelivery();
        uint _sequence,_life;
        bool _seeded;
        AbilityId _desired,_requested;
        ulong _equipTick;
        bool _equipPending;
        ModifierId _requestedModifier,_desiredModifier;
        bool _hasModifierRequest,_modifierRequestStarted,_modifierPending;
        ulong _modifierRequestTick,_modifierTick;
        int _frame=-1;
        CombatGestureGate _gesture=new CombatGestureGate();
        CombatInput _sample;
        Camera _camera;
        uint _actorId;
        ulong _ownerId;
        public int Dropped {get;private set;}
        void Seed(in CombatState state)
        {
            if(_seeded&&_life==state.life)return;
            _sequence=state.consumed;_life=state.life;_delivery.Reset();_seeded=true;
            _desired=state.equipped;_requested=AbilityId.None;_equipPending=false;_hasModifierRequest=_modifierRequestStarted=_modifierPending=false;_desiredModifier=state.selectedModifier;_gesture=new CombatGestureGate();_frame=-1;
        }
        bool Aim(out Vector3 point)
        {
            point=default;
            if(!_camera)_camera=Camera.main;
            if(!_camera||Mouse.current==null)return false;
            var ray=_camera.ScreenPointToRay(Mouse.current.position.ReadValue());
            if(!Physics.Raycast(ray,out var hit,200,ControllerContract.WorldMask,QueryTriggerInteraction.Ignore))return false;
            point=hit.point;return CombatContract.Finite(point);
        }
        bool Push(AbilityId ability,TriggerKind trigger,ulong tick,ModifierId modifier=ModifierId.None)
        {
            Vector3 point=default;
            bool aim=(trigger==TriggerKind.Press||trigger==TriggerKind.Release)&&Aim(out point);
            var command=new CombatCommand {sequence=unchecked(_sequence+1),life=_life,tick=tick,
                ability=ability,trigger=trigger,point=point,validAim=aim,modifier=modifier};
            if(_delivery.Push(command))
            {
#if CAPSULE_SMOKE_TESTS || CAPSULE_COMBAT_DIAGNOSTICS
                InputPipelineJournal.Command(0, _actorId, command, tick, 1, _ownerId);
#endif
                _sequence=command.sequence;return true;
            }
#if CAPSULE_SMOKE_TESTS || CAPSULE_COMBAT_DIAGNOSTICS
            InputPipelineJournal.Command(0, _actorId, command, tick, 4, _ownerId);
#endif
            Dropped++;return false;
        }
        public void RequestWeapon(AbilityId id){if(CombatContract.Primary(id))_requested=id;}
        public void RequestModifier(ModifierId id){if(CombatContract.KnownModifier(id)){_requestedModifier=id;_hasModifierRequest=true;_modifierRequestStarted=false;}}
        public void Capture(in CombatState state,ulong tick,uint actorId=0,ulong ownerId=0)
        {
            _actorId=actorId;_ownerId=ownerId;
            Seed(state);
            if(_frame==Time.frameCount)return;
            _frame=Time.frameCount;
            _delivery.Prune(state.life,tick,_actorId,_ownerId);
            var k=Keyboard.current;var m=Mouse.current;
            bool blocked=!Application.isFocused||LabUiInput.KeyboardBlocked||!state.Alive;
            bool overUi=m!=null&&LabUiInput.PointerBlocked(m.position.ReadValue());
            if(_equipPending&&(tick<_equipTick||tick-_equipTick>CombatContract.BufferTicks))_equipPending=false;
            if(!_equipPending)_desired=CombatContract.Primary(state.equipped)?state.equipped:AbilityId.Bolt;
            if(!blocked&&k!=null)
            {
                if(k.digit1Key.wasPressedThisFrame)_requested=AbilityId.Strike;
                if(k.digit2Key.wasPressedThisFrame)_requested=AbilityId.Bolt;
                if(k.digit3Key.wasPressedThisFrame)_requested=AbilityId.Ray;
                if(k.digit4Key.wasPressedThisFrame)_requested=AbilityId.GroundBox;
                if(k.digit5Key.wasPressedThisFrame)_requested=AbilityId.Channel;
                if(k.digit6Key.wasPressedThisFrame)_requested=AbilityId.Charge;
            }
            if(!blocked&&!overUi&&m!=null&&Mathf.Abs(m.scroll.ReadValue().y)>.01f)
                _requested=(AbilityId)(1+((int)_desired-1+(m.scroll.ReadValue().y>0?5:1))%6);
            bool changed=false;
            if(!blocked&&CombatContract.Primary(_requested)&&(_requested!=_desired||_requested!=state.equipped))
            {
                if(Push(_requested,TriggerKind.Equip,tick))
                {_desired=_requested;_equipPending=true;_equipTick=tick;changed=true;}
            }
            _requested=AbilityId.None;
            if(_modifierPending&&(tick<_modifierTick||tick-_modifierTick>CombatContract.BufferTicks||state.selectedModifier==_desiredModifier))_modifierPending=false;
            if(!_modifierPending)_desiredModifier=state.selectedModifier;
            if(_hasModifierRequest)
            {
                if(!_modifierRequestStarted){_modifierRequestStarted=true;_modifierRequestTick=tick;}
                if(blocked||tick<_modifierRequestTick||tick-_modifierRequestTick>CombatContract.BufferTicks||_requestedModifier==_desiredModifier)
                    _hasModifierRequest=false;
                else if(Push(AbilityId.None,TriggerKind.SetModifier,_modifierRequestTick,_requestedModifier))
                {_desiredModifier=_requestedModifier;_modifierPending=true;_modifierTick=_modifierRequestTick;_hasModifierRequest=false;}
            }
            _gesture.Sample(m!=null&&m.leftButton.isPressed,overUi,blocked,changed);
            _sample=default;
            if(blocked){_delivery.Reset();return;}
            if(_gesture.Press)Push(_desired,TriggerKind.Press,tick);
            if(_gesture.Release&&_desired==AbilityId.Charge)Push(AbilityId.Charge,TriggerKind.Release,tick);
            _sample.channelHeld=_gesture.Held&&_desired==AbilityId.Channel;
            _sample.chargeHeld=_gesture.Held&&_desired==AbilityId.Charge;
            if(_sample.channelHeld)_sample.validAim=Aim(out _sample.point);
        }
        public CombatInput Read(in CombatState state,ulong tick,uint actorId=0,ulong ownerId=0)
        {
            _actorId=actorId;_ownerId=ownerId;
            Seed(state);
            if(!Application.isFocused||LabUiInput.KeyboardBlocked||!state.Alive){_delivery.Reset();return default;}
            CombatInput result=_sample;_delivery.CopyInto(ref result,state.life,tick,_actorId,_ownerId);
            return result;
        }
        public void Reset(){_seeded=false;_delivery.Reset();_camera=null;_frame=-1;}
    }
}
