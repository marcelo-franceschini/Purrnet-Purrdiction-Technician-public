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
        AbilityDefinitionId _desiredDefinition,_requestedDefinition;
        ulong _equipTick;
        bool _equipPending;
        ModifierId _requestedModifier,_desiredModifier;
        bool _hasModifierRequest,_modifierRequestStarted,_modifierPending;
        ulong _modifierRequestTick,_modifierTick;
        int _frame=-1;
        CombatGestureGate _gesture=new CombatGestureGate();
        CombatInput _sample;
        Camera _camera;
        // Identity stamped on journal records (smoke/diagnostics only); set by each capture and read.
        uint _actorId;
        ulong _ownerId;
        public int Dropped {get;private set;}
#if UNITY_EDITOR
        [System.Serializable]
        public struct CaptureDiagnostics
        {
            public uint captures,leftFrames,blockedFrames,overUiFrames,gesturePresses,pressCommands,readsWithPress;
            public uint lastPressSequence;
            public ulong lastPressTick,lastReadTick;
            public bool lastAimValid;
            public Vector3 lastAim;
        }
        CaptureDiagnostics _diagnostics;
        public CaptureDiagnostics Diagnostics => _diagnostics;
#endif
        void Seed(in CombatState state)
        {
            if(_seeded&&_life==state.life)return;
            var firstRequest=_seeded?AbilityId.None:_requested;
            var firstDefinition=_seeded?AbilityDefinitionId.None:_requestedDefinition;
            _sequence=state.consumed;
            _life=state.life;
            _delivery.Reset();
            _seeded=true;
            _desired=state.equipped;
            _requested=AbilityId.None;
            _equipPending=false;
            _hasModifierRequest=_modifierRequestStarted=_modifierPending=false;
            _desiredModifier=state.selectedModifier;
            _gesture=new CombatGestureGate();
            _frame=-1;
            _desiredDefinition=state.equippedDefinition;
            _requestedDefinition=AbilityDefinitionId.None;
            _requested=firstRequest;
            _requestedDefinition=firstDefinition;
        }
        bool Aim(out Vector3 point)
        {
            point=default;
            if(!_camera)_camera=GameCamera.Main;
            if(!_camera||Mouse.current==null)return false;
            var ray=_camera.ScreenPointToRay(Mouse.current.position.ReadValue());
            if(!Physics.Raycast(ray,out var hit,200,ControllerContract.WorldMask,QueryTriggerInteraction.Ignore))return false;
            point=hit.point;
            return CombatContract.Finite(point);
        }
        bool Push(AbilityId ability,TriggerKind trigger,ulong tick,ModifierId modifier=ModifierId.None)
        {
            Vector3 point=default;
            bool aim=(trigger==TriggerKind.Press||trigger==TriggerKind.Release)&&Aim(out point);
            var command=new CombatCommand {sequence=unchecked(_sequence+1),life=_life,tick=tick,
                ability=ability,definition=ability==AbilityId.None?AbilityDefinitionId.None:_desiredDefinition,trigger=trigger,point=point,validAim=aim,
                    modifier=modifier};
            if(_delivery.Push(command))
            {
                _sequence=command.sequence;
#if CAPSULE_SMOKE_TESTS || CAPSULE_COMBAT_DIAGNOSTICS
                InputPipelineJournal.Command(0,_actorId,command,tick,1,_ownerId);
#endif
#if UNITY_EDITOR
                if(trigger==TriggerKind.Press)
                {
                    _diagnostics.pressCommands++;
                    _diagnostics.lastPressSequence=command.sequence;
                    _diagnostics.lastPressTick=tick;
                    _diagnostics.lastAimValid=aim;
                    _diagnostics.lastAim=point;
                }
#endif
                return true;
            }
#if CAPSULE_SMOKE_TESTS || CAPSULE_COMBAT_DIAGNOSTICS
            InputPipelineJournal.Command(0,_actorId,command,tick,4,_ownerId);
#endif
            Dropped++;
            return false;
        }
        public void RequestWeapon(AbilityId id)
        {
            if(CombatContract.Primary(id))
            {
                _requested=id;
                _requestedDefinition=AbilityDefinitionId.None;
            }
        }
        public void RequestDefinition(AbilityDefinitionId id)
        {
            var definition=AbilityDefinitions.Get(id);
            if(AbilityDefinitions.Known(definition.spec.id,id))
            {
                _requested=definition.spec.id;
                _requestedDefinition=id;
            }
        }
        public void RequestModifier(ModifierId id)
        {
            if(CombatContract.KnownModifier(id))
            {
                _requestedModifier=id;
                _hasModifierRequest=true;
                _modifierRequestStarted=false;
            }
        }
        public void Capture(in CombatState state,ulong tick,uint actorId=0,ulong ownerId=0)
        {
            _actorId=actorId;
            _ownerId=ownerId;
            Seed(state);
            if(_frame==Time.frameCount)return;
            _frame=Time.frameCount;
            _delivery.Prune(state.life,tick,_actorId,_ownerId);
            var k=Keyboard.current;
            var m=Mouse.current;
            bool blocked=!Application.isFocused||LabUiInput.KeyboardBlocked||!state.Alive;
            bool overUi=m!=null&&LabUiInput.PointerBlocked(m.position.ReadValue());
#if UNITY_EDITOR
            _diagnostics.captures++;
            if(m!=null&&m.leftButton.isPressed)_diagnostics.leftFrames++;
            if(blocked)_diagnostics.blockedFrames++;
            if(overUi)_diagnostics.overUiFrames++;
#endif
            if(_equipPending&&(tick<_equipTick||tick-_equipTick>CombatContract.BufferTicks))_equipPending=false;
            if(!_equipPending)
            {
                _desired=CombatContract.Primary(state.equipped)?state.equipped:AbilityId.Bolt;
                _desiredDefinition=state.equippedDefinition;
            }
            if(!blocked&&k!=null)
            {
                if(k.digit1Key.wasPressedThisFrame)RequestFamily(AbilityId.Strike);
                if(k.digit2Key.wasPressedThisFrame)RequestFamily(AbilityId.Bolt);
                if(k.digit3Key.wasPressedThisFrame)RequestFamily(AbilityId.Ray);
                if(k.digit4Key.wasPressedThisFrame)RequestFamily(AbilityId.GroundBox);
                if(k.digit5Key.wasPressedThisFrame)RequestFamily(AbilityId.Channel);
                if(k.digit6Key.wasPressedThisFrame)RequestFamily(AbilityId.Charge);
            }
            if(!blocked&&!overUi&&m!=null&&Mathf.Abs(m.scroll.ReadValue().y)>.01f)
                RequestDefinition(AbilityDefinitions.Cycle(_desired,_desiredDefinition,m.scroll.ReadValue().y>0?-1:1));
            bool changed=false;
            if(!blocked&&CombatContract.Primary(_requested)&&(_requested!=_desired||_requested!=state.equipped||
                AbilityDefinitions.Canonical(_requested,_requestedDefinition)!=AbilityDefinitions.Canonical(_desired,_desiredDefinition)||
                AbilityDefinitions.Canonical(_requested,_requestedDefinition)!=AbilityDefinitions.Canonical(state.equipped,state.equippedDefinition)))
            {
                var previousDefinition=_desiredDefinition;
                _desiredDefinition=_requestedDefinition;
                if(Push(_requested,TriggerKind.Equip,tick))
                {
                    _desired=_requested;
                    _equipPending=true;
                    _equipTick=tick;
                    changed=true;
                }
                else _desiredDefinition=previousDefinition;
            }
            _requested=AbilityId.None;
            _requestedDefinition=AbilityDefinitionId.None;
            if(_modifierPending&&(tick<_modifierTick||tick-_modifierTick>CombatContract.BufferTicks||state.selectedModifier==_desiredModifier)
                )_modifierPending=false;
            if(!_modifierPending)_desiredModifier=state.selectedModifier;
            if(_hasModifierRequest)
            {
                if(!_modifierRequestStarted)
                {
                    _modifierRequestStarted=true;
                    _modifierRequestTick=tick;
                }
                if(blocked||tick<_modifierRequestTick||tick-_modifierRequestTick>CombatContract.BufferTicks||_requestedModifier==_desiredModifier)
                    _hasModifierRequest=false;
                else if(Push(AbilityId.None,TriggerKind.SetModifier,_modifierRequestTick,_requestedModifier))
                {
                    _desiredModifier=_requestedModifier;
                    _modifierPending=true;
                    _modifierTick=_modifierRequestTick;
                    _hasModifierRequest=false;
                }
            }
            _gesture.Sample(m!=null&&m.leftButton.isPressed,overUi,blocked,changed);
#if UNITY_EDITOR
            if(_gesture.Press)_diagnostics.gesturePresses++;
#endif
            _sample=default;
            if(blocked)
            {
                _delivery.Reset();
                return;
            }
            if(_gesture.Press)Push(_desired,TriggerKind.Press,tick);
            bool charged=AbilityDefinitions.Get(_desired,_desiredDefinition).charged;
            if(_gesture.Release&&charged)Push(_desired,TriggerKind.Release,tick);
            _sample.channelHeld=_gesture.Held&&_desired==AbilityId.Channel;
            _sample.chargeHeld=_gesture.Held&&charged;
            if(_sample.channelHeld)_sample.validAim=Aim(out _sample.point);
        }
        void RequestFamily(AbilityId family)
        {
            if(!AbilityDefinitions.ExamplesEnabled)
            {
                RequestWeapon(family);
                return;
            }
            for(int i=0;i<AbilityDefinitions.Count;i++)
            {
                var id=AbilityDefinitions.At(i);
                if(AbilityDefinitions.Get(id).spec.id==family)
                {
                    RequestDefinition(id);
                    return;
                }
            }
        }
        public CombatInput Read(in CombatState state,ulong tick,uint actorId=0,ulong ownerId=0)
        {
            _actorId=actorId;
            _ownerId=ownerId;
            Seed(state);
            if(!Application.isFocused||LabUiInput.KeyboardBlocked||!state.Alive)
            {
                _delivery.Reset();
                return default;
            }
            CombatInput result=_sample;
            _delivery.CopyInto(ref result,state.life,tick,_actorId,_ownerId);
#if UNITY_EDITOR
            for(int i=0;i<result.count;i++)if(result.Get(i).trigger==TriggerKind.Press)
            {
                _diagnostics.readsWithPress++;
                _diagnostics.lastReadTick=tick;
                break;
            }
#endif
            return result;
        }
        public void Reset()
        {
            _seeded=false;
            _delivery.Reset();
            _camera=null;
            _frame=-1;
        }
    }
}
