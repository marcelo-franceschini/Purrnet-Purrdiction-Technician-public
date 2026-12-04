using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using CapsuleGame;
using CapsuleGame.Combat;
using PurrNet;
using PurrNet.Prediction;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Golden master of CombatWorld itself. Scripted and seeded fights run through the real simulation (melee, bolts with
/// every motion, rays with lag history, channels, charges, areas with every mode, modifiers, capacity and overflow) under a
/// scripted ICombatNetwork. After every tick the observable state is serialized field by field and folded into a SHA-256
/// chain, so any change to projectiles, areas, actors or world counters changes the chain.
/// Compared with Scripts/golden/combat-world-golden.json, regenerated only by `capsule.py golden --update`.
/// </summary>
public static class CombatWorldGolden
{
    const float Delta = 1f / 60f;
    const int ScriptedLag = 3;
    // Placement abilities (areas, ballistic throws) need a surface under the aim point: AbilitySimulation.ValidPlacement.
    const float GroundAim = .04f;
    static readonly Vector3[] Layout =
    {
        new Vector3(0, 0, 0), new Vector3(-4, 0, 0), new Vector3(0, 0, 6), new Vector3(3, 0, 9), new Vector3(-3, 0, 4), new Vector3(6, 0, 3)
    };
    static readonly Dictionary<Type, FieldInfo[]> FieldCache = new Dictionary<Type, FieldInfo[]>();

    sealed class Cast
    {
        public ulong Tick;
        public int Caster;
        public AbilityDefinitionId Key;
        public TriggerKind Trigger;
        public ModifierId Modifier;
        public Vector3 Aim;
        public uint Sequence;
    }

    sealed class Hold
    {
        public ulong From, Until;
        public int Caster;
    }

    sealed class Scenario
    {
        public string Name;
        public ulong Ticks;
        public int Casters = 2;
        // Scenarios that must spawn at least one projectile or area, so a silent regression cannot pass.
        public bool MustSpawn;
        public readonly List<Cast> Casts = new List<Cast>();
        public readonly List<Hold> Holds = new List<Hold>();
        public Action<Fixture> Setup;
        public Action<Fixture, ulong> Move;
    }

    sealed class Fixture
    {
        public Scene Scene;
        public CombatWorld World;
        public ScriptedNetwork Network;
        public readonly List<CombatActor> Actors = new List<CombatActor>();
        public readonly List<Vector3> Spawns = new List<Vector3>();
    }

    // The network the simulation sees. Spawns go through Instantiate with a deterministic id, and deletions are deferred
    // to the end of the tick, as the match does. Historical poses are the present poses displaced by PastOffset.
    sealed class ScriptedNetwork : ICombatNetwork
    {
        public ulong Tick;
        public int Spawned, Removed;
        public readonly Dictionary<Collider, Vector3> PastOffset = new Dictionary<Collider, Vector3>();
        readonly List<GameObject> _deleted = new List<GameObject>();
        uint _nextId = 1000;

        public bool IsServer => true;
        public bool IsVerified => false;
        public bool IsRunning => false;
        public ulong LocalTickInContext => Tick;

        public double LagCompensationTick(PlayerID? player, ulong tick) => tick >= ScriptedLag ? tick - ScriptedLag : 0;

        public bool TryResolveHistory(double predictionTick, out double colliderTick)
        {
            colliderTick = predictionTick;
            return predictionTick >= 0 && predictionTick <= Tick;
        }

        public bool TryHistoricalCollider(double predictionTick, Collider collider, out HistoricalCollider sample, out double colliderTick)
        {
            sample = default;
            if (!TryResolveHistory(predictionTick, out colliderTick)) return false;
            sample = new HistoricalCollider
            {
                enabled = collider.enabled,
                position = collider.transform.position + Offset(collider),
                rotation = collider.transform.rotation,
                scale = collider.transform.lossyScale
            };
            return true;
        }

        public int RaycastHistory(double predictionTick, Ray ray, RaycastHit[] hits, float length, int mask)
        {
            if (PastOffset.Count == 0)
                return Physics.RaycastNonAlloc(ray, hits, length, mask, QueryTriggerInteraction.Collide);
            // Rewind the displaced colliders to their historical pose, cast, then restore the present pose exactly.
            var moved = new List<(Transform transform, Vector3 position)>();
            foreach (var pair in PastOffset)
            {
                if (!pair.Key) continue;
                moved.Add((pair.Key.transform, pair.Key.transform.position));
                pair.Key.transform.position += pair.Value;
            }
            Physics.SyncTransforms();
            int count = Physics.RaycastNonAlloc(ray, hits, length, mask, QueryTriggerInteraction.Collide);
            foreach (var entry in moved) entry.transform.position = entry.position;
            Physics.SyncTransforms();
            return count;
        }

        public T Spawn<T>(GameObject prefab, Vector3 position, Quaternion rotation, PlayerID? owner) where T : Component
        {
            var created = UnityEngine.Object.Instantiate(prefab, position, rotation);
            Spawned++;
            var component = created.GetComponent<T>();
            if (component is PredictedIdentity identity)
                identity.id = new PredictedComponentID(new PredictedObjectID(_nextId++), 0);
            Wake(created);
            return component;
        }

        public void Delete(PredictedIdentity identity)
        {
            if (!identity) return;
            Removed++;
            identity.gameObject.SetActive(false);
            Sleep(identity.gameObject);
            _deleted.Add(identity.gameObject);
        }

        public void Flush()
        {
            foreach (var go in _deleted)
                if (go) UnityEngine.Object.DestroyImmediate(go);
            _deleted.Clear();
        }

        Vector3 Offset(Collider collider) => PastOffset.TryGetValue(collider, out var offset) ? offset : Vector3.zero;
    }

    public static SortedDictionary<string, string> Collect()
    {
        // Physics and the actor registry must hold only the fixtures. RunGoldenBatch opens ControllerLab first, whose floor
        // ramp and actors would otherwise take part in the fights. The batch workspace is disposable and is never saved,
        // so its scenes are replaced here. An interactive editor keeps its open scenes, so this harness refuses to run there.
        if (!Application.isBatchMode)
            throw new InvalidOperationException("Run the CombatWorld golden in a batch workspace; it replaces the open scenes.");
        string openBefore = SceneManager.GetActiveScene().path;
        var first = Pass();
        var second = Pass();
        // Same process, same code: two passes must agree before the values are trusted as a golden.
        foreach (var pair in first)
        {
            if (second.TryGetValue(pair.Key, out var again) && again == pair.Value) continue;
            throw new InvalidOperationException("CombatWorld golden is not deterministic in one process: " + pair.Key + " gave " +
                pair.Value + " then " + (again ?? "nothing") + ".");
        }
        // The fixtures replaced the open scene. Reopen the scene that was open before: the batch goes on to the lab build, whose
        // preflight requires the saved ControllerLab to be the only open scene. An untitled scene is replaced by an empty one.
        if (string.IsNullOrEmpty(openBefore))
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        else
            EditorSceneManager.OpenScene(openBefore, OpenSceneMode.Single);
        return first;
    }

    static SortedDictionary<string, string> Pass()
    {
        var results = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var profile = ScriptableObject.CreateInstance<AbilityCatalogue>();
        try
        {
            // The scenarios use the example abilities, so the same example catalogue as the example golden is installed.
            profile.definitions = CombatContract.Defaults();
            profile.includeExamples = true;
            CombatContract.Install(profile);
            // Every scenario runs and every failure is reported together, so one pass shows all the problems.
            var problems = new List<string>();
            foreach (var scenario in Scenarios())
            {
                try
                {
                    results["combatworld." + scenario.Name] = Run(scenario);
                }
                catch (InvalidOperationException e)
                {
                    problems.Add(e.Message);
                }
            }
            if (problems.Count > 0) throw new InvalidOperationException(string.Join("\n", problems));
        }
        finally
        {
            CombatNetwork.Override = null;
            CombatContract.ResetDefaults();
            UnityEngine.Object.DestroyImmediate(profile);
        }
        return results;
    }

    static string Run(Scenario scenario)
    {
        var fixture = Build(scenario);
        try
        {
            var schedule = Schedule(scenario);
            var chain = string.Empty;
            var observed = new StringBuilder();
            for (ulong tick = 1; tick <= scenario.Ticks; tick++)
            {
                fixture.Network.Tick = tick;
                scenario.Move?.Invoke(fixture, tick);
                Physics.SyncTransforms();
                for (int i = 0; i < fixture.Actors.Count; i++)
                {
                    var actor = fixture.Actors[i];
                    ref var state = ref actor.State;
                    var input = new CombatInput { validAim = true };
                    bool held = Held(scenario, i, tick);
                    input.channelHeld = held;
                    input.chargeHeld = held;
                    if (schedule.TryGetValue((i, tick), out var cast))
                    {
                        var definition = AbilityDefinitions.Get(cast.Key);
                        // Scaffolding, as AbilityNextChecks.Equipped does: the caster holds the ability it casts.
                        state.equipped = definition.spec.id;
                        state.equippedDefinition = cast.Key;
                        input.count = 1;
                        input.point = cast.Aim;
                        input.a = new CombatCommand
                        {
                            ability = definition.spec.id, definition = cast.Key, sequence = cast.Sequence, life = state.life,
                            tick = tick, trigger = cast.Trigger, modifier = cast.Modifier, point = cast.Aim, validAim = true
                        };
                    }
                    AbilitySimulation.Begin(ref state, input, true, tick, actor.transform.position, false, false, false,
                        Math.Max(0, (double)tick - ScriptedLag), actor.ObjectId);
                    if (AbilitySimulation.Respawn(ref state, tick)) actor.transform.position = fixture.Spawns[i];
                }
                foreach (var actor in fixture.Actors) fixture.World.SpawnPending(actor);
                fixture.World.Step(Delta);
                fixture.Network.Flush();
                observed.Clear();
                Observe(observed, fixture);
                chain = Fold(chain, observed.ToString());
            }
            long activations = 0, rejections = 0;
            foreach (var actor in fixture.Actors)
            {
                activations += actor.State.activations;
                rejections += actor.State.rejections;
            }
            if (activations == 0)
            {
                var caster = fixture.Actors[0].State;
                throw new InvalidOperationException("Scenario " + scenario.Name + " accepted no ability (rejections " + caster.rejections +
                    ", last failure " + caster.lastFailure + "); the golden would protect nothing.");
            }
            if (scenario.MustSpawn && fixture.Network.Spawned == 0)
                throw new InvalidOperationException("Scenario " + scenario.Name + " spawned no projectile or area; it would protect nothing.");
            return "chain=" + chain + ";activations=" + activations + ";rejections=" + rejections + ";hits=" + fixture.World.HitCount + ";overflows=" +
                fixture.World.OverflowCount + ";spawned=" + fixture.Network.Spawned + ";removed=" + fixture.Network.Removed + ";liveBolts=" +
                CombatProjectile.Instances.Count + ";liveAreas=" + CombatArea.Instances.Count;
        }
        finally
        {
            Teardown(fixture);
        }
    }

    // Edit Mode runs no Awake or OnEnable for components the harness creates, so CombatWorld.Current and the registries would
    // stay empty. Play mode runs these hooks; the harness calls the same ones, declared by the CapsuleGame classes, in Unity's
    // order: Awake, then OnEnable when an object is created, and OnDisable when it is removed.
    static void Wake(GameObject go)
    {
        var parts = Parts(go);
        foreach (var part in parts) Hook(part, "Awake");
        foreach (var part in parts) Hook(part, "OnEnable");
    }

    static void Sleep(GameObject go)
    {
        foreach (var part in Parts(go)) Hook(part, "OnDisable");
    }

    static MonoBehaviour[] Parts(GameObject go) => go.GetComponents<MonoBehaviour>()
        .Where(c => c && (c.GetType().Namespace ?? "").StartsWith("CapsuleGame", StringComparison.Ordinal)).ToArray();

    static void Hook(MonoBehaviour part, string name)
    {
        part.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly)?.Invoke(part, null);
    }

    static Fixture Build(Scenario scenario)
    {
        // A Single scene replaces the previous fixture, and its objects leave the physics world and the actor registries.
        var fixture = new Fixture { Scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single) };
        fixture.Network = new ScriptedNetwork();
        CombatNetwork.Override = fixture.Network;
        AddGround();
        fixture.World = new GameObject("Combat golden world").AddComponent<CombatWorld>();
        Wake(fixture.World.gameObject);
        fixture.World.projectilePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CombatLabAuthoring.ProjectilePath);
        fixture.World.areaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CombatLabAuthoring.AreaPath);
        for (int i = 0; i < Layout.Length && i < scenario.Casters + 2; i++)
        {
            fixture.Spawns.Add(Layout[i]);
            fixture.Actors.Add(SpawnActor(fixture, (uint)(i + 1), Layout[i]));
        }
        scenario.Setup?.Invoke(fixture);
        Physics.SyncTransforms();
        return fixture;
    }

    static CombatActor SpawnActor(Fixture fixture, uint id, Vector3 point)
    {
        var obj = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(CombatLabAuthoring.DummyPath));
        obj.transform.position = point;
        Wake(obj);
        var actor = obj.GetComponent<CombatActor>();
        actor.RefreshReferences();
        actor.Identity.id = new PredictedComponentID(new PredictedObjectID(id), 0);
        actor.State = CombatState.Initial();
        actor.hurtbox.Bind();
        if (!CombatActor.Actors.Contains(actor)) CombatActor.Actors.Add(actor);
        return actor;
    }

    static void Teardown(Fixture fixture)
    {
        CombatNetwork.Override = null;
        CombatActor.Actors.Clear();
        CombatProjectile.Instances.Clear();
        CombatArea.Instances.Clear();
        CombatShotWorld.Reset();
    }

    // Each cast is keyed by caster and tick. Sequences are assigned per caster in tick order, like a real client's counter.
    static Dictionary<(int, ulong), Cast> Schedule(Scenario scenario)
    {
        var schedule = new Dictionary<(int, ulong), Cast>();
        var sequence = new uint[scenario.Casters + 2];
        foreach (var cast in scenario.Casts.OrderBy(c => c.Tick).ThenBy(c => c.Caster))
        {
            if (schedule.ContainsKey((cast.Caster, cast.Tick)))
                throw new InvalidOperationException("Scenario " + scenario.Name + " schedules two casts for caster " + cast.Caster +
                    " at tick " + cast.Tick + ".");
            cast.Sequence = ++sequence[cast.Caster];
            schedule.Add((cast.Caster, cast.Tick), cast);
        }
        return schedule;
    }

    static bool Held(Scenario scenario, int caster, ulong tick)
    {
        foreach (var hold in scenario.Holds)
            if (hold.Caster == caster && tick >= hold.From && tick <= hold.Until) return true;
        return false;
    }

    static void Observe(StringBuilder sb, Fixture fixture)
    {
        var world = fixture.World;
        sb.Append("world hits=").Append(world.HitCount).Append(" overflows=").Append(world.OverflowCount)
            .Append(" work=").Append(world.LastQueryWork).Append(" actors=").Append(world.ActorCount).Append('\n');
        foreach (var actor in fixture.Actors)
        {
            sb.Append("actor ").Append(actor.ObjectId).Append(' ');
            Dump(sb, actor.State);
            sb.Append(" at ");
            Dump(sb, actor.transform.position);
            sb.Append('\n');
        }
        foreach (var shot in CombatProjectile.Instances)
        {
            if (!shot) continue;
            sb.Append("bolt ").Append(shot.id.objectId).Append(' ');
            Dump(sb, shot.Snapshot);
            sb.Append(" at ");
            Dump(sb, shot.transform.position);
            sb.Append('\n');
        }
        foreach (var area in CombatArea.Instances)
        {
            if (!area) continue;
            sb.Append("area ").Append(area.id.objectId).Append(' ');
            Dump(sb, area.Snapshot);
            sb.Append(" at ");
            Dump(sb, area.transform.position);
            sb.Append('\n');
        }
    }

    static string Fold(string chain, string observed)
    {
        using var sha = SHA256.Create();
        var bytes = Encoding.UTF8.GetBytes(chain + "\n" + observed);
        return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
    }

    // Structural dump: every field in declaration order, recursively, so any change to the observable state changes the chain.
    static void Dump(StringBuilder sb, object value)
    {
        switch (value)
        {
            case null:
                sb.Append("null");
                return;
            case UnityEngine.Object unityObject:
                sb.Append(unityObject ? unityObject.name : "destroyed");
                return;
            case float f:
                sb.Append(f.ToString("R", CultureInfo.InvariantCulture));
                return;
            case double d:
                sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
                return;
            case Vector3 v:
                sb.Append('(').Append(v.x.ToString("R", CultureInfo.InvariantCulture)).Append(',').Append(v.y.ToString("R", CultureInfo.InvariantCulture))
                    .Append(',').Append(v.z.ToString("R", CultureInfo.InvariantCulture)).Append(')');
                return;
            case Quaternion q:
                sb.Append('(').Append(q.x.ToString("R", CultureInfo.InvariantCulture)).Append(',').Append(q.y.ToString("R", CultureInfo.InvariantCulture))
                    .Append(',').Append(q.z.ToString("R", CultureInfo.InvariantCulture))
                    .Append(',').Append(q.w.ToString("R", CultureInfo.InvariantCulture)).Append(')');
                return;
            case Array array:
                sb.Append('[');
                foreach (var item in array)
                {
                    Dump(sb, item);
                    sb.Append(',');
                }
                sb.Append(']');
                return;
        }
        var type = value.GetType();
        if (type.IsPrimitive || type.IsEnum || value is string)
        {
            sb.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
            return;
        }
        if (!FieldCache.TryGetValue(type, out var fields))
        {
            fields = type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            FieldCache.Add(type, fields);
        }
        sb.Append(type.Name).Append('{');
        foreach (var field in fields)
        {
            sb.Append(field.Name).Append('=');
            Dump(sb, field.GetValue(value));
            sb.Append(';');
        }
        sb.Append('}');
    }

    // ---- scenarios -------------------------------------------------------------------------------------------------

    static IEnumerable<Scenario> Scenarios()
    {
        var ahead = new Vector3(0, 1, 6);
        // Placement aims stay clear of the targets: the placement ray ends at the aim point and would hit a target standing on it.
        var ground = new Vector3(0, GroundAim, 3);
        var overhead = new Vector3(1.5f, GroundAim, 3);
        var wallAim = new Vector3(2, 1, 5.5f);

        // The melee targets stand inside reach; the default layout puts them out of it.
        yield return Single("melee-weaponspin", 80, AbilityDefinitionId.WeaponSpin, ahead).With(s =>
            s.Setup = f => f.Actors[2].transform.position = new Vector3(0, 0, 1.4f));
        yield return Single("melee-thrust", 60, AbilityDefinitionId.Thrust, ahead).With(s =>
            s.Setup = f => f.Actors[2].transform.position = new Vector3(0, 0, 1.4f));
        yield return Single("bolt-straight", 120, AbilityDefinitionId.ArcaneBolt, ahead);
        yield return Single("bolt-fan", 120, AbilityDefinitionId.FanShot, ahead);
        yield return Single("bolt-piercing", 120, AbilityDefinitionId.PiercingBolt, ahead);
        yield return Single("bolt-returning", 200, AbilityDefinitionId.ReturningBlade, ahead);
        yield return Single("bolt-ballistic", 240, AbilityDefinitionId.Grenade, overhead);
        yield return Single("bolt-ricochet", 160, AbilityDefinitionId.RicochetBolt, wallAim).With(s =>
            s.Setup = f => AddWall(f, new Vector3(0, 1, 5), new Vector3(8, 2, .5f)));
        yield return Single("bolt-homing", 200, AbilityDefinitionId.HomingOrb, ahead).With(s =>
            s.Move = (f, t) => f.Actors[2].transform.position = f.Spawns[2] + Drift(3, t, 2.5f));
        yield return Single("ray-lagged", 60, AbilityDefinitionId.PrecisionRay, ahead).With(s =>
            s.Setup = f => f.Network.PastOffset[f.Actors[2].hurtbox.Collider] = Vector3.right * .3f);
        yield return Single("ray-telegraphed", 60, AbilityDefinitionId.TelegraphedRay, ahead);
        yield return Single("channel-beam", 120, AbilityDefinitionId.SustainedBeam, ahead).With(s =>
            s.Holds.Add(new Hold { From = 10, Until = 80, Caster = 0 }));
        yield return Single("channel-cone", 100, AbilityDefinitionId.ConeBreath, ahead).With(s =>
            s.Holds.Add(new Hold { From = 10, Until = 70, Caster = 0 }));
        yield return Single("charge-orb", 120, AbilityDefinitionId.ChargedOrb, ahead).With(s =>
        {
            s.Holds.Add(new Hold { From = 10, Until = 60, Caster = 0 });
            s.Casts.Add(new Cast { Tick = 61, Caster = 0, Key = AbilityDefinitionId.ChargedOrb, Trigger = TriggerKind.Release, Aim = ahead });
        });
        yield return Single("area-eruption", 120, AbilityDefinitionId.GroundEruption, ground);
        yield return Single("area-trap", 200, AbilityDefinitionId.ProximityTrap, new Vector3(0, GroundAim, 3)).With(s =>
            s.Move = (f, t) => f.Actors[2].transform.position = f.Spawns[2] + Vector3.back * Mathf.Clamp01((t > 20 ? (t - 20) : 0) / 60f) * 4f);
        yield return Single("area-ring", 160, AbilityDefinitionId.ExpandingRing, ground);
        yield return Single("area-blizzard", 200, AbilityDefinitionId.Blizzard, ground);
        yield return Single("area-sustained", 160, AbilityDefinitionId.SustainedBlizzard, ground).With(s =>
            s.Holds.Add(new Hold { From = 10, Until = 120, Caster = 0 }));
        yield return Single("dot-modifier", 300, AbilityDefinitionId.ArcaneBolt, ahead).With(s =>
        {
            s.Casts[0].Modifier = ModifierId.DamageOverTime;
            for (ulong t = 80; t < 280; t += 40)
                s.Casts.Add(new Cast { Tick = t, Caster = 0, Key = AbilityDefinitionId.ArcaneBolt, Trigger = TriggerKind.Press,
                    Modifier = ModifierId.DamageOverTime, Aim = ahead });
        });
        yield return Overflow();
        for (ulong seed = 1; seed <= 6; seed++) yield return Fuzz(seed);
    }

    static Scenario Single(string name, ulong ticks, AbilityDefinitionId key, Vector3 aim, int caster = 0, ulong at = 10)
    {
        var scenario = new Scenario
        {
            Name = name, Ticks = ticks,
            MustSpawn = name.StartsWith("bolt-", StringComparison.Ordinal) || name.StartsWith("area-", StringComparison.Ordinal) ||
                name.StartsWith("dot-", StringComparison.Ordinal)
        };
        scenario.Casts.Add(new Cast { Tick = at, Caster = caster, Key = key, Trigger = TriggerKind.Press, Aim = aim });
        return scenario;
    }

    static Scenario With(this Scenario scenario, Action<Scenario> configure)
    {
        configure(scenario);
        return scenario;
    }

    static Scenario Overflow()
    {
        var scenario = new Scenario { Name = "overflow-bolts", Ticks = 400, Casters = 2, MustSpawn = true };
        for (ulong t = 3; t < 400; t += 2)
            for (int caster = 0; caster < 2; caster++)
                scenario.Casts.Add(new Cast { Tick = t, Caster = caster, Key = AbilityDefinitionId.FanShot, Trigger = TriggerKind.Press,
                    Aim = new Vector3(0, 1, 6) });
        return scenario;
    }

    // Seeded traffic: casts, channels and charges at random ticks, with the targets moving and a displaced collider for lag.
    static Scenario Fuzz(ulong seed)
    {
        var scenario = new Scenario { Name = "fuzz-" + seed, Ticks = 1500, Casters = 2, MustSpawn = true };
        var keys = new[]
        {
            AbilityDefinitionId.WeaponSpin, AbilityDefinitionId.Thrust, AbilityDefinitionId.ArcaneBolt, AbilityDefinitionId.FanShot,
            AbilityDefinitionId.PiercingBolt, AbilityDefinitionId.HomingOrb, AbilityDefinitionId.RicochetBolt, AbilityDefinitionId.ReturningBlade,
            AbilityDefinitionId.Grenade, AbilityDefinitionId.PrecisionRay, AbilityDefinitionId.TelegraphedRay, AbilityDefinitionId.SustainedBeam,
            AbilityDefinitionId.ConeBreath, AbilityDefinitionId.ChargedOrb, AbilityDefinitionId.GroundEruption, AbilityDefinitionId.ProximityTrap,
            AbilityDefinitionId.ExpandingRing, AbilityDefinitionId.Blizzard, AbilityDefinitionId.SustainedBlizzard
        };
        var channels = new HashSet<AbilityDefinitionId>
        {
            AbilityDefinitionId.SustainedBeam, AbilityDefinitionId.ConeBreath, AbilityDefinitionId.SustainedBlizzard
        };
        var charges = new HashSet<AbilityDefinitionId> { AbilityDefinitionId.ChargedOrb };
        ulong state = seed * 0x9E3779B97F4A7C15UL + 1;
        var busyUntil = new ulong[scenario.Casters];
        for (ulong t = 2; t < scenario.Ticks; t++)
        {
            ulong roll = Next(ref state);
            if (roll % 7 != 0) continue;
            int caster = (int)((roll >> 8) % (ulong)scenario.Casters);
            if (t < busyUntil[caster]) continue;
            var key = keys[(roll >> 16) % (ulong)keys.Length];
            float height = AbilityDefinitions.Get(key).Placement ? GroundAim : 1f;
            var aim = new Vector3(((int)((roll >> 32) % 9) - 4) * .6f, height, 3 + (float)((roll >> 40) % 6));
            scenario.Casts.Add(new Cast { Tick = t, Caster = caster, Key = key, Trigger = TriggerKind.Press, Aim = aim });
            if (channels.Contains(key) || charges.Contains(key))
            {
                ulong length = 5 + (roll >> 48) % 40;
                scenario.Holds.Add(new Hold { From = t, Until = t + length, Caster = caster });
                if (charges.Contains(key))
                    scenario.Casts.Add(new Cast { Tick = t + length + 1, Caster = caster, Key = key, Trigger = TriggerKind.Release, Aim = aim });
                busyUntil[caster] = t + length + 2;
            }
            else busyUntil[caster] = t + 1;
        }
        scenario.Setup = f =>
        {
            AddWall(f, new Vector3(0, 1, 5), new Vector3(8, 2, .5f));
            f.Network.PastOffset[f.Actors[2].hurtbox.Collider] = Vector3.left * (.4f + seed * .1f);
        };
        scenario.Move = (f, t) =>
        {
            f.Actors[2].transform.position = f.Spawns[2] + Drift(seed, t, 1.5f);
            f.Actors[3].transform.position = f.Spawns[3] + Drift(seed + 9, t, 2f);
        };
        return scenario;
    }

    // The ground is a cube whose top face sits at y = 0.
    static void AddGround()
    {
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "Combat golden ground";
        ground.transform.position = new Vector3(0, -.5f, 0);
        ground.transform.localScale = new Vector3(80, 1, 80);
    }

    static void AddWall(Fixture fixture, Vector3 center, Vector3 size)
    {
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = "Combat golden wall";
        wall.transform.position = center;
        wall.transform.localScale = size;
    }

    static ulong Next(ref ulong state)
    {
        state ^= state << 13;
        state ^= state >> 7;
        state ^= state << 17;
        return state;
    }

    static Vector3 Drift(ulong seed, ulong tick, float amplitude)
    {
        float phase = seed * .37f;
        return new Vector3(Mathf.Sin(tick * .045f + phase) * amplitude, 0, Mathf.Cos(tick * .031f + phase * .5f) * amplitude * .5f);
    }
}
