using System;
using CapsuleGame.Combat;
using PurrNet;
using PurrNet.Prediction;
using PurrNet.Modules;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace CapsuleGame
{
    // Client presentation only. Gameplay mutations go through owner input.
    public sealed class SessionOverlay : MonoBehaviour
    {
        public NetworkManager network;
        public PredictionManager prediction;
#if UNITY_EDITOR || !UNITY_SERVER
        public VisualTreeAsset layout;
        public StyleSheet stylesheet;
        public PanelSettings panelSettings;
        GameObject _ui;
        PanelSettings _panel;
        VisualElement _root,_weapons,_toolbar,_drawer,_help,_target;
        Label _connection,_equipped,_hint,_healthText,_manaText,_dashText,_shieldText,_feedback,_targetName,_targetValue;
        Label _playerDetail,_networkDetail,_collisionDetail,_targetEffects;
        ProgressBar _health,_mana,_shield,_cast,_targetHealth;
        DummyDamageNumbers _damageNumbers;
        DropdownField _abilityDropdown,_modifierDropdown;
        readonly System.Collections.Generic.List<AbilityDefinitionId> _abilityChoices=new System.Collections.Generic.List<AbilityDefinitionId>();
        readonly System.Collections.Generic.List<ModifierId> _modifierChoices=new System.Collections.Generic.List<ModifierId>();
        AbilityDefinitionId _shownDefinition;
        readonly RaycastHit[] _targetHits=new RaycastHit[32];
        Button _volumes,_source,_freeze;
        CapsuleMotor _local;
        CapsuleInputReader _input;
        Camera _camera;
        LocalLabAuthenticator _auth;
        bool _drawerOpen,_helpOpen,_targetShown;
        int _width,_height;
        float _refresh,_feedbackUntil;
        uint _rejections,_life;
        AbilityId _shownWeapon;
        ModifierId _shownModifier;
        string _notice="";
        Func<Vector2,bool> _pointerGate;
        Func<bool> _keyboardGate;
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
        CombatDebugView _debug;
#endif
        public VisualElement Root=>_root;
        public bool HelpOpen=>_helpOpen;
        public bool InspectorOpen=>_drawerOpen;

        void OnEnable()
        {
            if(!Application.isPlaying||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)return;
            if(!layout||!stylesheet||!panelSettings){Debug.LogError("Training HUD assets are missing.",this);return;}
            _panel=Instantiate(panelSettings); // View sizing must never mutate the authored asset.
            _ui=new GameObject("Local Training HUD");
            _ui.AddComponent<AbilityPresentation>();
            var document=_ui.AddComponent<UIDocument>();
            document.panelSettings=_panel;document.visualTreeAsset=layout;
            _root=document.rootVisualElement.Q("hud");_root.styleSheets.Add(stylesheet);
            _drawerOpen=_helpOpen=_targetShown=false;
            _shownWeapon=AbilityId.None;
            var font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if(font)_root.style.unityFontDefinition=FontDefinition.FromFont(font);
            _damageNumbers=new DummyDamageNumbers(_root);
            _weapons=_root.Q("weapons");_toolbar=_root.Q("toolbar");_drawer=_root.Q("drawer");_help=_root.Q("help");_target=_root.Q("target");
            _abilityDropdown=_root.Q<DropdownField>("abilities");
            _modifierDropdown=_root.Q<DropdownField>("modifiers");
            _abilityChoices.Clear();var abilityNames=new System.Collections.Generic.List<string>();
            for(int i=0;i<AbilityDefinitions.Count;i++)
            {
                var key=AbilityDefinitions.At(i);_abilityChoices.Add(key);abilityNames.Add(AbilityDefinitions.Get(key).name);
            }
            _abilityDropdown.choices=abilityNames;
            _abilityDropdown.RegisterValueChangedCallback(e=>
            {
                int index=_abilityDropdown.choices.IndexOf(e.newValue);
                if(_input&&index>=0)_input.RequestDefinition(_abilityChoices[index]);
            });
            _modifierDropdown.RegisterValueChangedCallback(e=>
            {
                int index=_modifierDropdown.choices.IndexOf(e.newValue);
                if(_input&&index>=0)_input.RequestModifier(_modifierChoices[index]);
            });
            _connection=L("connection");_equipped=L("equipped");_hint=L("action-hint");_healthText=L("health-label");_manaText=L("mana-label");
            _dashText=L("dash-label");_shieldText=L("shield-label");_feedback=L("feedback");_targetName=L("target-name");_targetValue=L("target-value");
            _playerDetail=L("player-detail");_networkDetail=L("network-detail");_collisionDetail=L("collision-detail");
            _targetEffects=L("target-effects");
            _health=_root.Q<ProgressBar>("health");_mana=_root.Q<ProgressBar>("mana");_shield=_root.Q<ProgressBar>("shield");_cast=_root.Q<ProgressBar>("cast-progress");_targetHealth=_root.Q<ProgressBar>("target-health");
            Bind("inspector",()=>ShowInspector(!_drawerOpen));Bind("close-drawer",()=>ShowInspector(false));
            Bind("help-button",()=>ShowHelp(!_helpOpen));Bind("close-help",()=>ShowHelp(false));
            _volumes=Bind("volumes",ToggleVolumes);_source=Bind("source-button",CycleSource);
            _freeze=Bind("freeze-button",Freeze);Bind("older-button",Older);
            foreach(var button in _root.Query<Button>().ToList())button.focusable=false;
            foreach(var label in _root.Query<Label>().ToList())label.pickingMode=PickingMode.Ignore;
            _pointerGate=BlocksPointer;
            _keyboardGate=()=>_helpOpen||DropdownOpen||Application.isFocused&&Keyboard.current!=null&&Keyboard.current.hKey.wasPressedThisFrame;
            LabUiInput.PointerBlocker=_pointerGate;LabUiInput.KeyboardBlocker=_keyboardGate;
            _width=_height=0;_refresh=0;
            _auth=network?network.GetComponent<LocalLabAuthenticator>():null;
#if !(UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS)
            _volumes.text="Volumes unavailable";_volumes.SetEnabled(false);
            _source.SetEnabled(false);_freeze.SetEnabled(false);_root.Q<Button>("older-button").SetEnabled(false);
#endif
        }
        Label L(string name)=>_root.Q<Label>(name);
        Button Bind(string name,Action action){var button=_root.Q<Button>(name);button.clicked+=action;return button;}
        static void Text(Label label,string value){if(label.text!=value)label.text=value;}
        static void Bar(ProgressBar bar,float value){if(Mathf.Abs(bar.value-value)>.02f)bar.value=value;}
        public static string Name(AbilityId id)=>id==AbilityId.GroundBox?"Ground Box":id.ToString();
        bool DropdownOpen=>_root?.panel?.visualTree.Q(className:"unity-base-dropdown")!=null;
        bool BlocksPointer(Vector2 screen)
        {
            if(_root==null)return false;
            if(Application.isFocused&&Keyboard.current!=null&&Keyboard.current.f1Key.wasPressedThisFrame)return true;
            if(_helpOpen||_root.panel==null||_root.layout.width<1)return true;
            Vector2 point=RuntimePanelUtils.ScreenToPanel(_root.panel,new Vector2(screen.x,Screen.height-screen.y));
            var picked=_root.panel.Pick(point);
            bool interactive=picked is Button||picked is DropdownField||picked?.GetFirstAncestorOfType<Button>()!=null||picked?.GetFirstAncestorOfType<DropdownField>()!=null;
            return DropdownOpen||interactive||_weapons.worldBound.Contains(point)||_toolbar.worldBound.Contains(point)||_drawerOpen&&_drawer.worldBound.Contains(point);
        }
        public void ShowInspector(bool show){_drawerOpen=show;if(_drawer!=null)_drawer.style.display=show?DisplayStyle.Flex:DisplayStyle.None;_refresh=0;}
        public void ShowHelp(bool show){_helpOpen=show;if(_help!=null)_help.style.display=show?DisplayStyle.Flex:DisplayStyle.None;}
        void Update()
        {
            if(_root==null)return;
            if(!_camera)_camera=Camera.main;
            _damageNumbers.Update(_camera);
            if(_width!=Screen.width||_height!=Screen.height)
            {
                _width=Screen.width;_height=Screen.height;
                _panel.scale=Mathf.Clamp(Mathf.Min(Screen.width/1280f,Screen.height/720f),.8f,1.4f);
                _root.EnableInClassList("compact",Screen.width/_panel.scale<1040||Screen.height/_panel.scale<500);
                _root.EnableInClassList("tiny",Screen.height/_panel.scale<430);
            }
            var k=Keyboard.current;
            if(Application.isFocused&&k!=null)
            {
                if(k.f1Key.wasPressedThisFrame)ShowInspector(!_drawerOpen);
                if(k.hKey.wasPressedThisFrame)ShowHelp(!_helpOpen);
                if(k.escapeKey.wasPressedThisFrame){ShowHelp(false);ShowInspector(false);}
            }
            if(_local!=CapsuleMotor.Local)
            {
                _local=CapsuleMotor.Local;_input=_local?_local.GetComponent<CapsuleInputReader>():null;
                _rejections=_life=0;_feedbackUntil=_refresh=0;
                _targetShown=false;_target.style.display=DisplayStyle.None;
            }
            bool usable=_local&&_local.Snapshot.combat.Alive;
            if(_weapons.enabledSelf!=usable)_weapons.SetEnabled(usable);
            if(_local)
            {
                var state=_local.Snapshot.combat;UpdateCast(state);
                if(state.equipped!=_shownWeapon){_shownWeapon=state.equipped;_refresh=0;}
                if(state.equippedDefinition!=_shownDefinition){_shownDefinition=state.equippedDefinition;_refresh=0;}
                if(state.selectedModifier!=_shownModifier){_shownModifier=state.selectedModifier;_refresh=0;}
            }
            if(Time.unscaledTime<_refresh)return;
            _refresh=Time.unscaledTime+.1f;Refresh();
        }
        void Refresh()
        {
            Text(_connection,!network?"Disconnected":network.isServer?"Host | authoritative server":network.isClient?"Client | connected":$"Client | {network.clientState}");
            if(_auth&&_auth.LastDenialKind.HasValue)Text(_connection,"Connection denied | "+(_auth.LastDenial?.ToString()??_auth.LastDenialKind.ToString()));
            if(!_local){Text(_equipped,"Waiting for your player");Text(_healthText,"Health —");Text(_manaText,"Mana —");Text(_shieldText,"Shield —");Bar(_health,0);Bar(_mana,0);Bar(_shield,0);Bar(_cast,0);_target.style.display=DisplayStyle.None;return;}
            var motion=_local.Snapshot;var s=motion.combat;ulong tick=_local.predictionManager.localTick;
            Text(_connection,$"Player {_local.owner} | "+(network&&network.isServer?"Host":"Client")+" | Training");
            var definition=AbilityDefinitions.Get(s.equipped,s.equippedDefinition);var spec=definition.spec;
            Text(_equipped,definition.name);
            var deadline=s.cooldowns.Get(s.equipped);
            string cooldown=deadline>tick?$" | cooldown {(deadline-tick)/60f:0.0}s":"";
            Text(_hint,(s.equipped==AbilityId.Channel?"Hold LMB | channel":definition.charged?"Hold / release LMB | charge":$"LMB | press | {spec.cost} mana")+cooldown);
            int abilityIndex=_abilityChoices.IndexOf(AbilityDefinitions.Canonical(s.equipped,s.equippedDefinition));
            _abilityDropdown.SetValueWithoutNotify(abilityIndex>=0?_abilityDropdown.choices[abilityIndex]:definition.name);
            RefreshModifiers(definition,s.selectedModifier);
            Text(_healthText,$"Health {s.health} / 100");Text(_manaText,$"Mana {s.mana} / 100");Bar(_health,s.health);Bar(_mana,s.mana);
            Text(_dashText,motion.cooldown>0?$"Ctrl | Dash {motion.cooldown:0.0}s":"Ctrl | Dash ready");
            Text(_shieldText,$"Shield {s.shield} / {CombatContract.Shield}");Bar(_shield,s.shield);
            if(_life!=s.life){_life=s.life;_rejections=s.rejections;_feedbackUntil=0;}
            if(s.rejections>_rejections){_notice=Failure(s.lastFailure);_feedbackUntil=Time.unscaledTime+1.5f;}
            _rejections=s.rejections;
            Text(_feedback,!s.Alive?"Defeated | respawning...":Time.unscaledTime<_feedbackUntil?_notice:s.phase!=CastPhase.Ready?$"{AbilityDefinitions.Get(s.ability,s.definition).name} | {s.phase}":"Choose Abilities and Modifiers above | aim at the floor, then LMB");
            RefreshTarget();
            if(!_drawerOpen)return;
            Text(_playerDetail,$"Owner {_local.owner} | life {s.life}\nEquipped {Name(s.equipped)} | {s.ability}/{s.phase}\nHP {s.health} | mana {s.mana} | shield {s.shield}\nSpeed {_local.HorizontalSpeed:0.0} | {(motion.grounded?"Grounded":motion.sliding?"Sliding":"Airborne")}\nCasts {s.activations} | hits {s.hits}\nTraining: player attacks pass through players.");
            double rtt=network&&network.TryGetModule<TickManager>(out var ticks,false)?ticks.rtt*1000:0;
            Text(_networkDetail,$"Version {ControllerContract.Release} | protocol {ControllerContract.Protocol}\nTick {tick} | {ControllerContract.TickRate} Hz\nObserved RTT {rtt:0.0} ms\nInput starvation jumps {_local.predictionManager.starvationJumpsTotal}\nPrediction for local input; server verifies effects.\nAll clients share LabSpawn. Inspection never pauses gameplay.");
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
            if(!_debug)_debug=FindAnyObjectByType<CombatDebugView>();
            Text(_collisionDetail,_debug?_debug.Describe():"Waiting for collision capture.");
            _volumes.text=_debug&&_debug.Visible?"Volumes ON":"Volumes OFF";
            _freeze.text=_debug&&_debug.Frozen?"F3 | Unfreeze":"F3 | Freeze";
            _source.text=_debug?"F2 | "+_debug.SourceLabel:"F2 | Sources";
#else
            Text(_collisionDetail,"Collision capture is unavailable in this session.");
#endif
        }
        void RefreshModifiers(AbilityDefinition definition,ModifierId selected)
        {
            var choices=new System.Collections.Generic.List<ModifierId>();
            var names=new System.Collections.Generic.List<string>();
            for(int i=0;i<CombatContract.ModifierCount;i++)if(definition.Allows((ModifierId)i))
            {choices.Add((ModifierId)i);names.Add(i==0?"None":i==1?"Slow 50% / 3s":i==2?"Stun / 1s":i==3?"Silence / 2s":i==4?"Damage over time / 3s":"Bind / Snare / 2s");}
            bool changed=choices.Count!=_modifierChoices.Count;
            for(int i=0;!changed&&i<choices.Count;i++)changed=choices[i]!=_modifierChoices[i];
            if(changed){_modifierChoices.Clear();_modifierChoices.AddRange(choices);_modifierDropdown.choices=names;}
            int index=_modifierChoices.IndexOf(selected);
            _modifierDropdown.SetValueWithoutNotify(index>=0?names[index]:"None");
        }
        void UpdateCast(in CombatState s)
        {
            float value=0;ulong tick=_local.predictionManager.localTick;
            if(s.phase==CastPhase.Charging)value=Mathf.Clamp01((tick>=s.startTick?tick-s.startTick:0)/(float)CombatContract.MaxChargeTicks);
            else if(s.phase==CastPhase.Channel)
            {
                var d=AbilityDefinitions.Get(s.ability,s.definition);
                int duration=d.spec.duration+(d.Area==AreaMode.Sustained?d.spec.windup+d.warningTicks:0);
                value=1-Mathf.Clamp01((tick>=s.startTick?tick-s.startTick:0)/(float)duration);
            }
            else if(s.phase!=CastPhase.Ready&&CombatContract.Known(s.ability))
            {
                var spec=AbilityDefinitions.Get(s.ability,s.definition).spec;
                int duration=s.phase==CastPhase.Windup?spec.windup:s.phase==CastPhase.Active?spec.active:s.ability==AbilityId.Channel?6:spec.recovery;
                value=1-Mathf.Clamp01((s.phaseUntil>tick?s.phaseUntil-tick:0)/(float)Mathf.Max(1,duration));
            }
            Bar(_cast,value*100);
        }
        void RefreshTarget()
        {
            var actor=AimedTarget();
            var verified=actor?actor.VerifiedTargetState:null;
            bool show=verified.HasValue&&verified.Value.initialized;
            if(_targetShown!=show){_targetShown=show;_target.style.display=show?DisplayStyle.Flex:DisplayStyle.None;}
            if(!show)return;
            int health=verified.Value.health;
            Text(_targetName,actor.name.Replace("(Clone)",""));Bar(_targetHealth,health);
            Text(_targetValue,$"{health} / 100 | verified health");
            var state=verified.Value;ulong tick=actor.Manager.verifiedServerTick;
            Text(_targetEffects,Status("Slow",state.slowUntil,tick)+Status("Stun",state.stunUntil,tick)+Status("Silence",state.silenceUntil,tick)+Status("DoT",state.dotUntil,tick)+Status("Bind",state.bindUntil,tick));
        }
        static string Status(string name,ulong until,ulong tick)=>until>tick?$"{name} {(until-tick)/60f:0.0}s  ":"";
        CombatActor AimedTarget()
        {
            var mouse=Mouse.current;if(mouse==null||BlocksPointer(mouse.position.ReadValue()))return null;
            if(!_camera)_camera=Camera.main;if(!_camera)return null;
            int count=Physics.RaycastNonAlloc(_camera.ScreenPointToRay(mouse.position.ReadValue()),_targetHits,200,CombatContract.HitMask,QueryTriggerInteraction.Collide);
            if(count==0||count==_targetHits.Length)return null;
            float distance=float.MaxValue;Hurtbox closest=null;
            for(int i=0;i<count;i++)
            {
                var hit=_targetHits[i];var box=hit.collider.GetComponent<Hurtbox>();
                if(box&&(!box.Actor||box.Actor.IsPlayer))continue;
                if(hit.distance<distance){distance=hit.distance;closest=box;}
            }
            return closest?closest.Actor:null;
        }
        static string Failure(CombatFailure value)=>value switch
        {
            CombatFailure.Cooldown=>"That ability is cooling down.",CombatFailure.Resource=>"Not enough mana.",
            CombatFailure.Placement=>"Choose a clear surface within range.",CombatFailure.Aim=>"Aim at the training floor or a surface.",
            CombatFailure.Busy=>"Finish the current action or recovery.",CombatFailure.Stunned=>"Actions unavailable while stunned.",
            CombatFailure.NotEquipped=>"Select that weapon first.",CombatFailure.Expired=>"That input expired; press again.",CombatFailure.Silenced=>"Silenced: spells are unavailable.",
            CombatFailure.HistoryUnavailable=>"Hit history unavailable for that shot.",CombatFailure.Capacity=>"Too many active attacks; try again shortly.",
            CombatFailure.Cancelled=>"Action cancelled.",_=>"Action unavailable; press again."
        };
        void ToggleVolumes()
        {
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
            if(!_debug)_debug=FindAnyObjectByType<CombatDebugView>();
            if(_debug){_debug.Visible=!_debug.Visible;_volumes.text=_debug.Visible?"Volumes ON":"Volumes OFF";}
#endif
        }
        void CycleSource()
        {
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
            if(_debug)_debug.CycleSource();_refresh=0;
#endif
        }
        void Freeze()
        {
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
            if(_debug)_debug.ToggleFreeze();_refresh=0;
#endif
        }
        void Older()
        {
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
            if(_debug)_debug.Older();_refresh=0;
#endif
        }
        void OnDisable()
        {
            if(LabUiInput.PointerBlocker==_pointerGate)LabUiInput.PointerBlocker=null;
            if(LabUiInput.KeyboardBlocker==_keyboardGate)LabUiInput.KeyboardBlocker=null;
            if(_ui)Destroy(_ui);if(_panel)Destroy(_panel);
            _ui=null;_panel=null;_root=null;_local=null;_input=null;_damageNumbers=null;
        }
#endif
    }
}
