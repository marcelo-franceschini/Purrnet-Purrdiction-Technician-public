using System;
using System.Globalization;
using CapsuleGame.Combat;
using PurrNet;
using PurrNet.Modules;
using PurrNet.Prediction;
using PurrNet.Transports;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace CapsuleGame
{
    public sealed partial class SessionOverlay
    {
#if UNITY_EDITOR || !UNITY_SERVER
        void Refresh()
        {
            if (!_bootstrap && network) _bootstrap = network.GetComponent<LabSessionBootstrap>();

            bool connected = network && (network.isServer || network.isClient);
            if (connected && _autoCloseOnConnectPending)
            {
                _autoCloseOnConnectPending = false;
                if (_sessionModalOpen) ShowSessionModal(false);
            }

            string bootstrapError = _bootstrap ? _bootstrap.LastStatusError : "";
            if (!string.IsNullOrEmpty(bootstrapError) && bootstrapError != _lastErrorShown)
            {
                _lastErrorShown = bootstrapError;
                _autoCloseOnConnectPending = false;
                ShowSessionModal(true);
            }
            else if (string.IsNullOrEmpty(bootstrapError))
            {
                _lastErrorShown = "";
            }

            string connectionSummary = SessionStatusText.ConnectionSummary(network, _bootstrap, _auth, bootstrapError);
            Text(_connection, connectionSummary);
            if (_sessionStatus != null) Text(_sessionStatus, SessionStatusText.Detailed(network, _bootstrap));
            ShowSessionError(!string.IsNullOrEmpty(bootstrapError) ? bootstrapError : (_auth && _auth.LastDenialKind.HasValue ? SessionMessages
                .DescribeDenial(_auth.LastDenial, _auth.LastDenialKind.Value) : ""));
            if (_reconnectButton != null) _reconnectButton.SetEnabled(_bootstrap && _bootstrap.CanReconnect);
            if (_disconnectButton != null) _disconnectButton.SetEnabled(network && (network.isServer || network.isClient || network
                .clientState == ConnectionState.Connecting));
            if (_sessionButton != null) _sessionButton.text = connected ? "Sessão · Online" : "Sessão";

            if (!_local)
            {
                Text(_equipped, "Waiting for your player");
                Text(_healthText, "Health —");
                Text(_manaText, "Mana —");
                Text(_shieldText, "Shield —");
                Bar(_health, 0);
                Bar(_mana, 0);
                Bar(_shield, 0);
                Bar(_cast, 0);
                _target.style.display = DisplayStyle.None;
                return;
            }
            var motion = _local.Snapshot;
            var s = motion.combat;
            ulong tick = _local.predictionManager.localTick;
            Text(_connection, $"Player {_local.owner} | " + connectionSummary);
            var definition = AbilityDefinitions.Get(s.equipped, s.equippedDefinition);
            var spec = definition.spec;
            Text(_equipped, definition.name.ToUpperInvariant() + " | EQUIPPED");
            ulong deadline = s.cooldowns.Get(s.equipped);
            float remaining = deadline > tick ? (deadline - tick) / 60f : 0;
            string status = tick < s.stunUntil ? " | Stunned" : CombatContract.Spell(s.equipped) && tick < s.silenceUntil ? " | Silenced" :
                remaining > 0 ? $" | cooldown {remaining:0.0}s" : s.mana < spec.cost ? " | Low mana" : "";
            Text(_hint, (s.equipped == AbilityId.Channel ? "Hold LMB | channel" : definition.charged ? "Hold / release LMB | charge" :
                $"LMB | press | {spec.cost} mana") + status);
            Text(_healthText, $"Health {s.health} / 100");
            Text(_manaText, $"Mana {s.mana} / 100");
            Bar(_health, s.health);
            Bar(_mana, s.mana);
            Text(_dashText, motion.cooldown > 0 ? $"Ctrl | Dash {motion.cooldown:0.0}s" : "Ctrl | Dash ready");
            int abilityIndex = _abilityChoices.IndexOf(AbilityDefinitions.Canonical(s.equipped, s.equippedDefinition));
            _abilityDropdown.SetValueWithoutNotify(abilityIndex >= 0 ? _abilityDropdown.choices[abilityIndex] : definition.name);
            RefreshModifiers(definition, s.selectedModifier);
            Text(_shieldText, $"Shield {s.shield} / {CombatContract.Shield}");
            Bar(_shield, s.shield);
            if (_life != s.life)
            {
                _life = s.life;
                _rejections = s.rejections;
                _feedbackUntil = 0;
            }
            if (s.rejections > _rejections)
            {
                _notice = CombatFailureText.Describe(s.lastFailure);
                _feedbackUntil = Time.unscaledTime + 1.5f;
            }
            _rejections = s.rejections;
            Text(_feedback, !s.Alive ? "Defeated | respawning..." : Time.unscaledTime < _feedbackUntil ? _notice : s.phase != CastPhase.Ready ?
                $"{AbilityDefinitions.Get(s.ability, s.definition).name} | {s.phase}" : "Choose Abilities and Modifiers above | aim at the floor, then LMB");
            RefreshTarget();
            if (!_drawerOpen) return;
            Text(_playerDetail,
                $"Owner {_local.owner} | life {s.life}\nEquipped {Name(s.equipped)} | {s.ability}/{s.phase}\nHP {s.health} | mana {s.mana} | shield {s.shield}\nSpeed {_local.HorizontalSpeed:0.0} | {(motion.grounded ? "Grounded" : motion.sliding ? "Sliding" : "Airborne")}\nCasts {s.activations} | hits {s.hits}\nTraining: player attacks pass through players.");
            var pm = _local.predictionManager;
            double rtt = network && network.TryGetModule<TickManager>(out var ticks, false) ? ticks.rtt * 1000 : 0;
            ulong verifiedTick = pm ? pm.verifiedServerTick : 0;
            ulong leadTicks = tick >= verifiedTick ? tick - verifiedTick : 0;
            double verifiedConfirmMs = leadTicks * (1000.0 / ControllerContract.TickRate);
            var cfg = _bootstrap ? _bootstrap.RuntimeConfig : null;
            string modeLabel = cfg != null ? cfg.AccessMode.ToString() : "Loopback";
            double managedMiB = GC.GetTotalMemory(false) / (1024.0 * 1024.0);
            double nativeMiB = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024.0 * 1024.0);
            string pipelineLine = "";
#if CAPSULE_SMOKE_TESTS || CAPSULE_COMBAT_DIAGNOSTICS
            var pipe = InputPipelineJournal.Snapshot();
            pipelineLine = pipe.enabled
                ? $"\nPipeline O0-O9: {pipe.records}/{pipe.capacity} | drop {pipe.dropped} | faults {pipe.faults}"
                : "\nPipeline O0-O9: inativo (passe -capsuleInputTrace 1)";
#endif
            Text(_networkDetail,
                $"CapsuleLab {ControllerContract.Release} | proto {ControllerContract.Protocol} | {Application.platform} | {modeLabel}\n" +
                $"Tick {tick} (verified {verifiedTick}) | {ControllerContract.TickRate} Hz | Frame {_smoothedFrameMs:0.1} ms\n" +
                $"RTT transporte (ping): {rtt:0.0} ms\n" +
                $"Acao -> predicao local: {_lastPredictedActionMs:0.1} ms | janela verificada: ~{verifiedConfirmMs:0.0} ms\n" +
                $"Starvation jumps: {(pm ? pm.starvationJumpsTotal : 0)} | Clock skip/rec: {(pm ? pm.inputClockSkippedTicksTotal : 0)}/{(pm ? pm.inputClockRecoveredTicksTotal : 0)}\n" +
                $"MinLead snaps/pauses: {(pm ? pm.minLeadSnapsTotal : 0)}/{(pm ? pm.leadPausesTotal : 0)} | Rejeitados: {s.rejections} ({s.lastFailure})\n" +
                $"Mem processo (managed/native): {managedMiB:0.1}/{nativeMiB:0.1} MiB | Piso RAM S4-a: 768 MiB" +
                pipelineLine +
                "\nPrediction for local input; server verifies effects. RTT != acao->resultado visivel.");
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
            if (!_debug) _debug = FindAnyObjectByType<CombatDebugView>();
            Text(_collisionDetail, _debug ? _debug.Describe() : "Waiting for collision capture.");
            _volumes.text = _debug && _debug.Visible ? "Volumes ON" : "Volumes OFF";
            _freeze.text = _debug && _debug.Frozen ? "F3 | Unfreeze" : "F3 | Freeze";
            _source.text = _debug ? "F2 | " + _debug.SourceLabel : "F2 | Sources";
#else
            Text(_collisionDetail, "Collision capture is unavailable in this session.");
#endif
        }

        void UpdateActionLatencySample(in CapsuleMotor.MoveState motion, in CombatState s)
        {
            if (_trackingAction)
            {
                if (s.activations > _pendingActivations || motion.jumpActivations > _pendingJumps ||
                    motion.dashActivations > _pendingDashes || s.rejections > _pendingRejections)
                {
                    _lastPredictedActionMs = (Time.realtimeSinceStartupAsDouble - _pendingActionTime) * 1000.0;
                    _trackingAction = false;
                }
                else if (Time.realtimeSinceStartupAsDouble - _pendingActionTime > 1.0)
                {
                    _trackingAction = false;
                }
            }

            if (Application.isFocused && !LabUiInput.KeyboardBlocked && !_helpOpen && !_sessionModalOpen)
            {
                var m = Mouse.current;
                var k = Keyboard.current;
                bool mouseAction = m != null && m.leftButton.wasPressedThisFrame && !BlocksPointer(m.position.ReadValue());
                bool keyAction = k != null && (k.spaceKey.wasPressedThisFrame || k.leftCtrlKey.wasPressedThisFrame);
                if (mouseAction || keyAction)
                {
                    _pendingActionTime = Time.realtimeSinceStartupAsDouble;
                    _pendingActivations = s.activations;
                    _pendingJumps = motion.jumpActivations;
                    _pendingDashes = motion.dashActivations;
                    _pendingRejections = s.rejections;
                    _trackingAction = true;
                }
            }
        }

        void RefreshModifiers(AbilityDefinition definition, ModifierId selected)
        {
            var choices = new System.Collections.Generic.List<ModifierId>();
            var names = new System.Collections.Generic.List<string>();
            for (int i = 0; i < CombatContract.ModifierCount; i++)
            {
                if (!definition.Allows((ModifierId)i)) continue;
                choices.Add((ModifierId)i);
                names.Add(i == 0 ? "None" : i == 1 ? "Slow 50% / 3s" : i == 2 ? "Stun / 1s" : i == 3 ? "Silence / 2s" : i == 4 ? "Damage over time / 3s" :
                    "Bind / Snare / 2s");
            }
            bool changed = choices.Count != _modifierChoices.Count;
            for (int i = 0; !changed && i < choices.Count; i++) changed = choices[i] != _modifierChoices[i];
            if (changed)
            {
                _modifierChoices.Clear();
                _modifierChoices.AddRange(choices);
                _modifierDropdown.choices = names;
            }
            int index = _modifierChoices.IndexOf(selected);
            _modifierDropdown.SetValueWithoutNotify(index >= 0 ? names[index] : "None");
        }

        void UpdateCast(in CombatState s)
        {
            float value = 0;
            ulong tick = _local.predictionManager.localTick;
            if (s.phase == CastPhase.Charging) value = Mathf.Clamp01((tick >= s.startTick ? tick - s.startTick : 0) / (float)CombatContract.MaxChargeTicks);
            else if (s.phase == CastPhase.Channel)
            {
                var d = AbilityDefinitions.Get(s.ability, s.definition);
                int duration = d.spec.duration + (d.Area == AreaMode.Sustained ? d.spec.windup + d.warningTicks : 0);
                value = 1 - Mathf.Clamp01((tick >= s.startTick ? tick - s.startTick : 0) / (float)duration);
            }
            else if (s.phase != CastPhase.Ready && CombatContract.Known(s.ability))
            {
                var spec = AbilityDefinitions.Get(s.ability, s.definition).spec;
                int duration = s.phase == CastPhase.Windup ? spec.windup : s.phase == CastPhase.Active ? spec.active : s.ability == AbilityId.Channel ? 6 : spec
                    .recovery;
                value = 1 - Mathf.Clamp01((s.phaseUntil > tick ? s.phaseUntil - tick : 0) / (float)Mathf.Max(1, duration));
            }
            Bar(_cast, value * 100);
        }

        void RefreshTarget()
        {
            var actor = AimedTarget();
            var verified = actor ? actor.VerifiedTargetState : null;
            bool show = verified.HasValue && verified.Value.initialized;
            if (_targetShown != show)
            {
                _targetShown = show;
                _target.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (!show) return;
            int health = verified.Value.health;
            Text(_targetName, actor.name.Replace("(Clone)", ""));
            Bar(_targetHealth, health);
            Text(_targetValue, $"{health} / 100 | verified health");
            var state = verified.Value;
            ulong tick = actor.Manager.verifiedServerTick;
            Text(_targetEffects, Status("Slow", state.slowUntil, tick) + Status("Stun", state.stunUntil, tick) + Status("Silence", state.silenceUntil,
                tick) + Status("DoT", state.dotUntil, tick) + Status("Bind", state.bindUntil, tick));
        }

        static string Status(string name, ulong until, ulong tick) => until > tick ? $"{name} {(until - tick) / 60f:0.0}s  " : "";

        CombatActor AimedTarget()
        {
            var mouse = Mouse.current;
            if (mouse == null || BlocksPointer(mouse.position.ReadValue())) return null;
            if (!_camera) _camera = GameCamera.Main;
            if (!_camera) return null;
            int count = Physics.RaycastNonAlloc(_camera.ScreenPointToRay(mouse.position.ReadValue()), _targetHits, 200, CombatContract.HitMask,
                QueryTriggerInteraction.Collide);
            if (count == 0 || count == _targetHits.Length) return null;
            float distance = float.MaxValue;
            Hurtbox closest = null;
            for (int i = 0; i < count; i++)
            {
                var hit = _targetHits[i];
                var box = hit.collider.GetComponent<Hurtbox>();
                if (box && (!box.Actor || box.Actor.IsPlayer)) continue;
                if (hit.distance < distance)
                {
                    distance = hit.distance;
                    closest = box;
                }
            }
            return closest ? closest.Actor : null;
        }

        void ToggleVolumes()
        {
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
            if (!_debug) _debug = FindAnyObjectByType<CombatDebugView>();
            if (_debug)
            {
                _debug.Visible = !_debug.Visible;
                _volumes.text = _debug.Visible ? "Volumes ON" : "Volumes OFF";
            }
#endif
        }

        void CycleSource()
        {
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
            if (_debug) _debug.CycleSource();
            _refresh = 0;
#endif
        }

        void Freeze()
        {
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
            if (_debug) _debug.ToggleFreeze();
            _refresh = 0;
#endif
        }

        void Older()
        {
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
            if (_debug) _debug.Older();
            _refresh = 0;
#endif
        }
#endif
    }
}
