using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using CapsuleGame;
using CapsuleGame.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

// Edit Mode stand-in for the combat network. Abort reaches only Delete, which runs the release that OnDisable would run.
sealed class AbilityExampleAbortNetwork : ICombatNetwork
{
    public bool IsServer => true;
    public bool IsVerified => true;
    public bool IsRunning => false;
    public ulong LocalTickInContext => 0;
    public double LagCompensationTick(PurrNet.PlayerID? player, ulong tick) => tick;
    public bool TryResolveHistory(double predictionTick, out double colliderTick)
    {
        colliderTick = predictionTick;
        return false;
    }
    public bool TryHistoricalCollider(double predictionTick, Collider collider, out HistoricalCollider sample, out double colliderTick)
    {
        sample = default;
        colliderTick = predictionTick;
        return false;
    }
    public int RaycastHistory(double predictionTick, Ray ray, RaycastHit[] hits, float length, int mask) => 0;
    public T Spawn<T>(GameObject prefab, Vector3 position, Quaternion rotation, PurrNet.PlayerID? owner) where T : Component => null;
    public void Delete(PurrNet.Prediction.PredictedIdentity identity)
    {
        if (identity is CombatProjectile bolt) CombatShotWorld.Unbind(bolt, ref bolt.currentState);
    }
}

public static class AbilityExampleChecks
{
    public static string Run()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Run in Edit Mode.");
        var results = new List<(string name, bool passed)>();
        void Check(string name, bool passed) => results.Add((name, passed));
        var originalScene = SceneManager.GetActiveScene();
        var originalCatalogue = UnityEngine.Object.FindAnyObjectByType<CombatWorld>().catalogue;
        var profile = ScriptableObject.CreateInstance<AbilityCatalogue>();
        profile.definitions = CombatContract.Defaults();
        profile.includeExamples = true;
        Scene fixture = default;
        try
        {
            AbilityCatalogueAssets.Verify(Check);
            CombatContract.Install(profile);
            Check("twenty-six selectable stable definitions", AbilityDefinitions.Count == 26 &&
                Enumerable.Range(0, 26).Select(i => AbilityDefinitions.At(i)).Distinct().Count() == 26);
            var selected=AbilityDefinitions.At(0);
            var cycled=new HashSet<AbilityDefinitionId>();
            for(int i=0;i<AbilityDefinitions.Count;i++)
            {
                cycled.Add(selected);
                var family=AbilityDefinitions.Get(selected).spec.id;
                var next=AbilityDefinitions.Cycle(family,selected,1);
                Check("reverse wheel returns from "+next,AbilityDefinitions.Cycle(AbilityDefinitions.Get(next).spec.id,next,-1)==selected);
                selected=next;
            }
            Check("wheel reaches every definition and wraps",cycled.Count==26&&selected==AbilityDefinitions.At(0));
            Check("retired abilities rejected",!AbilityDefinitions.Known(AbilityId.Channel,(AbilityDefinitionId)40)&&!AbilityDefinitions.Known(AbilityId.Strike,
                (AbilityDefinitionId)41));
            for (int i = 0; i < AbilityDefinitions.Count; i++)
            {
                var d = AbilityDefinitions.Get(AbilityDefinitions.At(i));
                Check("legal definition " + d.key, AbilityDefinitions.Known(d.spec.id, d.key) && d.Allows(ModifierId.None));
            }
            Check("family mismatch rejected", !AbilityDefinitions.Known(AbilityId.Ray, AbilityDefinitionId.HeavyOrb));
            Check("unknown definition rejected", !AbilityDefinitions.Known(AbilityId.Bolt, (AbilityDefinitionId)255));
            Check("physical charge is not a spell", !CombatContract.Spell(AbilityDefinitions.Get(AbilityDefinitionId.ChargedSlash).spec.id));
            string examplesIdentity = CombatContract.Identity;
            profile.includeExamples = false;
            CombatContract.Install(profile);
            Check("reference catalogue excludes examples", AbilityDefinitions.Count == 6 && !AbilityDefinitions.Known(AbilityId.Strike, AbilityDefinitionId
                .Slash));
            Check("reference and examples have different identities", examplesIdentity != CombatContract.Identity);
            profile.includeExamples = true;
            CombatContract.Install(profile);
            var frozen = AbilityDefinitions.Get(AbilityDefinitionId.HeavyOrb);
            profile.definitions[1].speed = 99;
            Check("authored mutation does not change installed flight", frozen.spec.speed == 10 && AbilityDefinitions.Get(AbilityDefinitionId.HeavyOrb).spec
                .speed == 10);
            Vector3 position = new Vector3(-15, .04f, -12);
            CombatCommand Command(AbilityDefinitionId key, uint sequence, ulong tick, TriggerKind trigger = TriggerKind.Press) =>
                new CombatCommand { ability = AbilityDefinitions.Get(key).spec.id, definition = key, sequence = sequence,
                    life = 1, tick = tick, trigger = trigger, validAim = true, point = position + Vector3.forward * 5 };
            CombatInput Input(bool held, params CombatCommand[] commands)
            {
                var input = new CombatInput { count = (byte)commands.Length, chargeHeld = held, channelHeld = held };
                for (int i = 0; i < commands.Length; i++) input.Set(i, commands[i]);
                return input;
            }
            void Step(ref CombatState state, ulong tick, CombatInput input = default, bool sample = true, bool jump = false, bool dash = false, Vector3?
                at = null) =>
                AbilitySimulation.Begin(ref state, input, sample, tick, at ?? position, jump, dash, false, double.NaN);
            CombatState Equipped(AbilityDefinitionId key)
            {
                var state = CombatState.Initial();
                state.equipped = AbilityDefinitions.Get(key).spec.id;
                state.equippedDefinition = key;
                return state;
            }
            for (int i = 0; i < AbilityDefinitions.Count; i++)
            {
                var key = AbilityDefinitions.At(i);
                for (int m = 0; m < CombatContract.ModifierCount; m++)
                {
                    var state = Equipped(key);
                    var select = new CombatCommand { life = 1, sequence = 1, tick = 100,
                        trigger = TriggerKind.SetModifier, modifier = (ModifierId)m };
                    var input = Input(true, select, Command(key, 2, 100));
                    AbilitySimulation.Begin(ref state, input, true, 100, position, false, false, false, 97);
                    Check($"modifier {key}/{(ModifierId)m} accepted and committed", state.activations == 1 &&
                        state.selectedModifier == (ModifierId)m && state.castModifier == (ModifierId)m && state.rejections == 0);
                }
            }
            var s = Equipped(AbilityDefinitionId.Slash);
            Step(ref s, 100, Input(false, Command(AbilityDefinitionId.Thrust, 1, 100)));
            Check("same-family unequipped variant cannot fire", s.activations == 0 && s.lastFailure == CombatFailure.NotEquipped);
            var forged = Command(AbilityDefinitionId.Slash, 2, 101);
            forged.ability = AbilityId.Ray;
            Step(ref s, 101, Input(false, forged));
            Check("forged family and content pair rejected", s.activations == 0 && s.lastFailure == CombatFailure.Malformed);
            s = Equipped(AbilityDefinitionId.Slash);
            Step(ref s, 100, Input(false, Command(AbilityDefinitionId.Slash, 1, 100)));
            Step(ref s, 101, Input(false, Command(AbilityDefinitionId.Thrust, 2, 101, TriggerKind.Equip)));
            Check("switch keeps committed definition and windup", s.definition == AbilityDefinitionId.Slash && s.equippedDefinition == AbilityDefinitionId
                .Thrust && s.phaseUntil == 106);
            Step(ref s, 106);
            Check("committed slash uses its original damage", s.pendingDamage == 20 && s.phase == CastPhase.Active);
            Step(ref s, 112);
            Step(ref s, 124);
            Step(ref s, 125, Input(false, Command(AbilityDefinitionId.Thrust, 3, 125)));
            Step(ref s, 129);
            Check("variant switch cannot bypass family cooldown", s.activations == 1 && s.cooldowns.strike == 130);
            Step(ref s, 130);
            Check("buffered variant starts at original deadline", s.activations == 2 && s.definition == AbilityDefinitionId.Thrust && s.phaseUntil == 138);

            s = Equipped(AbilityDefinitionId.ChargedSlash);
            Step(ref s, 100, Input(true, Command(AbilityDefinitionId.ChargedSlash, 1, 100)));
            Step(ref s, 111, Input(false, Command(AbilityDefinitionId.ChargedSlash, 2, 111, TriggerKind.Release)));
            Check("short melee release has no damage or cooldown", s.phase == CastPhase.Ready && !s.pending && s.cooldowns.strike == 0);
            s = Equipped(AbilityDefinitionId.ChargedSlash);
            var initial = s;
            Step(ref s, 100, Input(true, Command(AbilityDefinitionId.ChargedSlash, 1, 100)));
            Step(ref s, 160, Input(false, Command(AbilityDefinitionId.ChargedSlash, 2, 160, TriggerKind.Release)));
            Check("full melee charge prepares instead of spawning projectile", s.phase == CastPhase.Windup && !s.pending && s.pendingDamage == 40 && s
                .phaseUntil == 166 && s.cooldowns.strike == 220 && s.cooldowns.charge == 0);
            Step(ref s, 166);
            var full = s;
            Check("full melee damage survives windup", s.phase == CastPhase.Active && s.pendingDamage == 40 && s.activations == 1);
            Step(ref s, 167, Input(false, Command(AbilityDefinitionId.ChargedSlash, 2, 160, TriggerKind.Release)));
            Check("repeated melee release is inert", s.activations == 1 && s.phase == CastPhase.Active && s.cooldowns.strike == 220);
            s = initial;
            Step(ref s, 100, Input(true, Command(AbilityDefinitionId.ChargedSlash, 1, 100)));
            Step(ref s, 160, Input(false, Command(AbilityDefinitionId.ChargedSlash, 2, 160, TriggerKind.Release)));
            Step(ref s, 166);
            Check("charged melee replay reproduces state", s.pendingDamage == full.pendingDamage && s.phaseUntil == full.phaseUntil && s.cooldowns
                .strike == full.cooldowns.strike);
            s = Equipped(AbilityDefinitionId.ChargedSlash);
            Step(ref s, 100, Input(true, Command(AbilityDefinitionId.ChargedSlash, 1, 100)));
            s.silenceUntil = 200;
            Step(ref s, 112, Input(false, Command(AbilityDefinitionId.ChargedSlash, 2, 112, TriggerKind.Release)));
            Check("silence does not cancel physical charged slash", s.phase == CastPhase.Windup && s.pendingDamage == 10);
            s = Equipped(AbilityDefinitionId.ChargedSlash);
            Step(ref s, 100, Input(true, Command(AbilityDefinitionId.ChargedSlash, 1, 100)));
            Step(ref s, 160, Input(true), jump: true);
            Check("jump cancels melee hold without attacking", s.phase == CastPhase.Ready && !s.pending && s.cooldowns.strike == 0);
            s = Equipped(AbilityDefinitionId.ChargedSlash);
            Step(ref s, 100, Input(true, Command(AbilityDefinitionId.ChargedSlash, 1, 100)));
            Step(ref s, 220, Input(true));
            Check("maximum hold cancels melee charge", s.phase == CastPhase.Ready && !s.pending);
            s = Equipped(AbilityDefinitionId.ChargedSlash);
            Step(ref s, 100, Input(true, Command(AbilityDefinitionId.ChargedSlash, 1, 100)));
            for (ulong tick = 101; tick <= 107; tick++) Step(ref s, tick, sample: false);
            Check("missing hold expires after grace", s.phase == CastPhase.Ready && !s.pending);
            s = Equipped(AbilityDefinitionId.ChargedSlash);
            Step(ref s, 100, Input(false, Command(AbilityDefinitionId.ChargedSlash, 1, 100), Command(AbilityDefinitionId.ChargedSlash, 2, 100, TriggerKind
                .Release)));
            Check("same-tick press-release cannot charge", s.activations == 0 && s.lastFailure == CombatFailure.Cancelled);

            s = Equipped(AbilityDefinitionId.TelegraphedRay);
            Step(ref s, 100, Input(false, Command(AbilityDefinitionId.TelegraphedRay, 1, 100)));
            var origin = s.castOrigin;
            var direction = s.direction;
            Check("announced ray waits and uses no old history", !s.pending && s.phase == CastPhase.Windup && s.mana == 85 && s.phaseUntil == 124);
            Check("announced ray blocks motor movement", AbilitySimulation.Movement(s, 101).speedScale == 0);
            Step(ref s, 123);
            Check("announced ray cannot fire early", !s.pending);
            Step(ref s, 124, at: position + Vector3.right * 3);
            Check("announced ray releases at fixed origin and direction", s.pending && s.castOrigin == origin && s.direction == direction && s
                .phase == CastPhase.Recovery && s.pendingDamage == 35);

            s = Equipped(AbilityDefinitionId.ArcaneBolt);
            var setSlow = new CombatCommand { life = 1, sequence = 1, tick = 100, trigger = TriggerKind.SetModifier, modifier = ModifierId.Slow };
            Step(ref s, 100, Input(false, setSlow, Command(AbilityDefinitionId.ArcaneBolt, 2, 100)));
            Check("ordered modifier is committed at press", s.castModifier == ModifierId.Slow);
            var setNone = setSlow;
            setNone.sequence = 3;
            setNone.tick = 101;
            setNone.modifier = ModifierId.None;
            Step(ref s, 101, Input(false, setNone));
            Check("later selection cannot rewrite committed modifier", s.castModifier == ModifierId.Slow && s.selectedModifier == ModifierId.None);
            s = Equipped(AbilityDefinitionId.SustainedBeam);
            var illegal = setSlow;
            illegal.modifier = (ModifierId)255;
            Step(ref s, 100, Input(false, illegal));
            Check("server still rejects unknown modifier", s.lastFailure == CombatFailure.Malformed && s.selectedModifier == ModifierId.None);
            var switched = Equipped(AbilityDefinitionId.SustainedBeam);
            switched.selectedModifier = ModifierId.Stun;
            Step(ref switched, 100, Input(false, Command(AbilityDefinitionId.Slash, 1, 100, TriggerKind.Equip)));
            Check("switching ability preserves selected stun", switched.equippedDefinition == AbilityDefinitionId.Slash && switched
                .selectedModifier == ModifierId.Stun);
            Step(ref s, 101, Input(true, Command(AbilityDefinitionId.SustainedBeam, 2, 101)));
            for (ulong tick = 102; tick <= 221; tick++) Step(ref s, tick, Input(true));
            Check("sustained beam retains nineteen pulses", s.pulses == 19 && s.phase == CastPhase.Recovery);

            var area = CombatArea.Data.Create(new ActorKey { id = 1, life = 1 }, 9, ModifierId.Slow, AbilityDefinitionId.Blizzard, 100);
            Check("living original source keeps autonomous field", area.CanContinue(new ActorKey { id = 1, life = 1 }, true));
            Check("source death ends autonomous field", !area.CanContinue(new ActorKey { id = 1, life = 1 }, false));
            Check("respawn cannot inherit old field", !area.CanContinue(new ActorKey { id = 1, life = 2 }, true));
            Check("another source cannot inherit field", !area.CanContinue(new ActorKey { id = 2, life = 1 }, true));
            var emitted = new List<ulong>();
            CombatArea.Data areaSnapshot = default;
            bool sameTickInert = true;
            for (ulong tick = 100; tick <= 320; tick++)
            {
                if (area.Advance(tick)) emitted.Add(tick);
                sameTickInert &= !area.Advance(tick);
                if (tick == 160) areaSnapshot = area;
            }
            Check("same tick never pulses twice across full lifecycle", sameTickInert);
            Check("blizzard has warning and six exact pulses", emitted.SequenceEqual(new ulong[] { 160, 190, 220, 250, 280, 310 }));
            Check("last pulse expires area at inclusive end", area.pulse == 6 && !area.initialized);
            var replay = areaSnapshot;
            int replayPulses = 0;
            for (ulong tick = 161; tick <= 320; tick++) if (replay.Advance(tick)) replayPulses++;
            Check("area snapshot owns pulse cadence on replay", replayPulses == 5 && replay.pulse == 6 && !replay.initialized);
            var late = CombatArea.Data.Create(default, 1, ModifierId.None, AbilityDefinitionId.Blizzard, 100);
            Check("late observation cannot create expired pulse", !late.Advance(311) && !late.initialized);
            var eruption = CombatArea.Data.Create(default, 1, ModifierId.None, AbilityDefinitionId.GroundEruption, 100);
            Check("eruption waits thirty ticks after creation", !eruption.Advance(129) && eruption.Advance(130) && !eruption.Advance(131));

            fixture = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(fixture);
            var targetObject = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(CombatLabAuthoring.DummyPath));
            var target = targetObject.GetComponent<CombatActor>();
            target.RefreshReferences();
            target.State = CombatState.Initial();
            target.hurtbox.Bind();
            var cylinder = CombatShape.Cylinder(position + Vector3.up, 2, 2);
            bool ContainsTarget()
            {
                Physics.SyncTransforms();
                CombatQueries.BeginPass();
                int count = CombatQueries.Query(cylinder, null, null, -1, out var failure);
                return failure == CombatFailure.None && Enumerable.Range(0, count).Any(i => CombatQueries.Contact(i).actor == target);
            }
            targetObject.transform.position = position + new Vector3(1.9f, 0, 1.9f);
            Check("radial query rejects hidden box corners", !ContainsTarget());
            targetObject.transform.position = position + Vector3.right * 2.35f;
            Check("radial query includes capsule radius at edge", ContainsTarget());
            targetObject.transform.position = position + Vector3.right * 2.41f;
            Check("radial query rejects outside edge", !ContainsTarget());
            targetObject.transform.position = position + Vector3.up * 3;
            Check("radial query cannot damage another floor", !ContainsTarget());
            targetObject.transform.position = position + new Vector3(2.35f, 1.9f, 0);
            Check("radial height edge respects rounded capsule cap", !ContainsTarget());
            targetObject.transform.position = position + Vector3.right * 1.8f;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = position + new Vector3(.9f, 1, 0);
            wall.transform.localScale = new Vector3(.1f, 3, 3);
            Physics.SyncTransforms();
            CombatQueries.BeginPass();
            Check("radial victim behind wall fails visibility", !CombatQueries.Visible(cylinder.origin, target, out var coverFailure) &&
                coverFailure == CombatFailure.None);
            var areaObject = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(CombatLabAuthoring.AreaPath));
            var field = areaObject.GetComponent<CombatArea>();
            field.Initialize(CombatArea.Data.Create(new ActorKey { id = 0, life = 1 }, 4, ModifierId.None, AbilityDefinitionId.Blizzard, 100));
            // Edit Mode does not execute this prefab's runtime OnEnable registry hook.
            if(!CombatArea.Instances.Contains(field))CombatArea.Instances.Add(field);
            // An unbound fixture world and area share the same (null) manager scope.
            // The authored world may retain an Editor binding after a Play session.
            var world = new GameObject("Capacity fixture world").AddComponent<CombatWorld>();
            Check("waiting blizzard reserves the per-source slot", !world.Capacity(0, AbilityId.GroundBox, AbilityDefinitionId.Blizzard));
            Check("another caster retains its own field slot", world.Capacity(1, AbilityId.GroundBox, AbilityDefinitionId.Blizzard));
            CombatArea.Instances.Remove(field);
            CombatShotWorld.Unbind(field);
            // The ECS working copy: the identity's state changes only through Store, and a release mid-step hands the working copy
            // back. A release between steps keeps what PurrNet wrote to currentState. Edit Mode runs no hooks, so Initialize binds.
            var shot = new GameObject("Working copy bolt").AddComponent<CombatProjectile>();
            shot.Initialize(new CombatProjectile.Data { activation = 7, damage = 3, left = 5, initialized = true });
            CombatShotWorld.Load(shot, shot.Snapshot);
            CombatShotWorld.Bolt(shot).left = 2;
            Check("bolt working copy stays out of currentState until stored", shot.Snapshot.left == 5);
            CombatShotWorld.Store(shot, ref shot.currentState);
            Check("bolt store copies the working copy back", shot.Snapshot.left == 2 && CombatShotWorld.IsBound(shot));
            CombatShotWorld.Load(shot, shot.Snapshot);
            CombatShotWorld.Bolt(shot).initialized = false;
            CombatShotWorld.Unbind(shot, ref shot.currentState);
            Check("bolt released mid-step hands the working copy back", !shot.Snapshot.initialized && !CombatShotWorld.IsBound(shot));
            CombatShotWorld.Bind(shot, shot.Snapshot);
            shot.currentState.left = 9;
            CombatShotWorld.Unbind(shot, ref shot.currentState);
            Check("bolt released between steps keeps the rewritten state", shot.Snapshot.left == 9);
            UnityEngine.Object.DestroyImmediate(shot.gameObject);
            var zone = new GameObject("Working copy area").AddComponent<CombatArea>();
            zone.Initialize(new CombatArea.Data { activation = 3, radius = 1, previousRadius = 1, initialized = true });
            CombatShotWorld.Load(zone, zone.Snapshot);
            CombatShotWorld.Area(zone).radius = 4;
            CombatShotWorld.Unbind(zone, ref zone.currentState);
            Check("area released mid-step hands the working copy back", zone.Snapshot.radius == 4 && !CombatShotWorld.IsBound(zone));
            UnityEngine.Object.DestroyImmediate(zone.gameObject);
            // The overflow path aborts gathered bolts through the same Load, Delete and Store order as a step.
            var doomed = new GameObject("Abort bolt").AddComponent<CombatProjectile>();
            doomed.Initialize(new CombatProjectile.Data { activation = 8, damage = 1, left = 4, initialized = true });
            var abortWorld = new GameObject("Abort fixture world").AddComponent<CombatWorld>();
            var previousNetwork = CombatNetwork.Override;
            CombatNetwork.Override = new AbilityExampleAbortNetwork();
            try
            {
                doomed.Abort(abortWorld);
            }
            finally
            {
                CombatNetwork.Override = previousNetwork;
            }
            Check("abort releases the bolt with its state left off", !doomed.Snapshot.initialized && !CombatShotWorld.IsBound(doomed));
            UnityEngine.Object.DestroyImmediate(abortWorld.gameObject);
            UnityEngine.Object.DestroyImmediate(doomed.gameObject);
            var hitSet = new CombatHitSet();
            hitSet.Begin();
            var hit = new CombatHit { sourceKey = new ActorKey { id = 1, life = 1 }, targetKey = new ActorKey { id = 2, life = 1 }, activation = 3,
                ability = AbilityId.GroundBox, pulse = 1 };
            Check("first field pulse admitted", hitSet.Add(hit) == CombatHitSet.Result.Added);
            Check("duplicate field pulse suppressed", hitSet.Add(hit) == CombatHitSet.Result.Duplicate);
            hit.pulse = 2;
            Check("next field pulse remains eligible", hitSet.Add(hit) == CombatHitSet.Result.Added);
            var layout = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(TrainingHudAuthoring.Folder + "/TrainingHud.uxml").CloneTree();
            Check("separate ability and modifier dropdowns", layout.Q<DropdownField>("abilities") != null && layout.Q<DropdownField>("modifiers") != null &&
                layout.Query<DropdownField>().ToList().Count == 2);
            Check("old slot controls removed", layout.Q("weapon-1") == null && layout.Q("modifier-0") == null);
        }
        finally
        {
            if (fixture.IsValid() && fixture.isLoaded) EditorSceneManager.CloseScene(fixture, true);
            if (originalScene.IsValid() && originalScene.isLoaded) SceneManager.SetActiveScene(originalScene);
            CombatContract.Install(originalCatalogue);
            UnityEngine.Object.DestroyImmediate(profile);
            Physics.SyncTransforms();
        }
        Directory.CreateDirectory("TestResults");
        File.WriteAllLines("TestResults/ability-example-checks.txt", results.Select(r => (r.passed ? "PASS " : "FAIL ") + r.name));
        int failures = results.Count(r => !r.passed);
        using(var xml=XmlWriter.Create("TestResults/ability-example-checks.xml",new XmlWriterSettings{Indent=true}))
        {
            xml.WriteStartElement("testsuite");
            xml.WriteAttributeString("name","AbilityExamples");
            xml.WriteAttributeString("tests",results.Count.ToString());
            xml.WriteAttributeString("failures",failures.ToString());
            foreach(var r in results)
            {
                xml.WriteStartElement("testcase");
                xml.WriteAttributeString("name",r.name);
                if(!r.passed)xml.WriteElementString("failure",r.name);
                xml.WriteEndElement();
            }
            xml.WriteEndElement();
        }
        if (failures > 0) throw new InvalidOperationException(string.Join("\n", results.Where(r => !r.passed).Select(r => r.name)));
        return $"{results.Count} ability example checks passed";
    }
}
