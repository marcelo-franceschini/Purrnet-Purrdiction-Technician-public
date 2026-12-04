using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace CapsuleGame.Combat
{
    // A bolt's working copy. Working is true only between Load and Store, the span of one step. Outside that span
    // PredictedIdentity.currentState is the truth: PurrNet snapshots and rolls back that field.
    public struct BoltState : IComponentData
    {
        public CombatProjectile.Data value;
        public bool working;
    }

    public struct AreaState : IComponentData
    {
        public CombatArea.Data value;
        public bool working;
    }

    // The ECS side of bolts and areas, in CombatEcs's world. An entity lives from OnEnable (or Initialize) to OnDisable, the span
    // of the Instances registries. Stepping keeps the objectId order of the golden. The GameObjects keep their transforms, their
    // PurrNet identity and the physics queries; spawn and delete stay with PurrNet.
    public static class CombatShotWorld
    {
        static EntityQuery _boltQuery, _areaQuery;
        static int _seen;
        static readonly Dictionary<CombatProjectile, Entity> BoltEntity = new Dictionary<CombatProjectile, Entity>();
        static readonly Dictionary<Entity, CombatProjectile> BoltOf = new Dictionary<Entity, CombatProjectile>();
        static readonly Dictionary<CombatArea, Entity> AreaEntity = new Dictionary<CombatArea, Entity>();
        static readonly Dictionary<Entity, CombatArea> AreaOf = new Dictionary<Entity, CombatArea>();
        static readonly CombatProjectile[] BoltOrder = new CombatProjectile[CombatContract.MaxBolts];
        static readonly CombatArea[] AreaOrder = new CombatArea[CombatContract.MaxAreas];
        static int _boltCount, _areaCount;

        // Bolts and areas that have an entity. Capacity counts over these keys without allocating.
        public static Dictionary<CombatProjectile, Entity>.KeyCollection LiveBolts => BoltEntity.Keys;
        public static Dictionary<CombatArea, Entity>.KeyCollection LiveAreas => AreaEntity.Keys;

        static bool Alive => CombatEcs.Alive;

        static EntityManager Entities
        {
            get
            {
                var manager = CombatEcs.Manager;
                if (CombatEcs.Replaced(ref _seen))
                {
                    // A replaced world took its entities with it, so the registries that point at them go too.
                    Forget();
                    _boltQuery = manager.CreateEntityQuery(typeof(BoltState));
                    _areaQuery = manager.CreateEntityQuery(typeof(AreaState));
                }
                return manager;
            }
        }

        public static bool IsBound(CombatProjectile bolt) => BoltEntity.ContainsKey(bolt);
        public static bool IsBound(CombatArea area) => AreaEntity.ContainsKey(area);

        // Copy-in outside a step, from OnEnable and Initialize. The entity takes the state and stays unworked.
        public static void Bind(CombatProjectile bolt, CombatProjectile.Data state) =>
            Entities.SetComponentData(EnsureBolt(bolt), new BoltState { value = state });

        public static void Bind(CombatArea area, CombatArea.Data state) =>
            Entities.SetComponentData(EnsureArea(area), new AreaState { value = state });

        // Copy-in at the start of a step. PurrNet may have rewritten currentState since the last step, so it is taken again.
        public static void Load(CombatProjectile bolt, CombatProjectile.Data state) =>
            Entities.SetComponentData(EnsureBolt(bolt), new BoltState { value = state, working = true });

        public static void Load(CombatArea area, CombatArea.Data state) =>
            Entities.SetComponentData(EnsureArea(area), new AreaState { value = state, working = true });

        // The working copy, for a step that has loaded the bolt. It is valid until the entity is destroyed, which only the
        // bolt's own Delete does; a step returns without touching it afterwards.
        public static ref CombatProjectile.Data Bolt(CombatProjectile bolt) =>
            ref Entities.GetComponentDataRW<BoltState>(BoltEntity[bolt]).ValueRW.value;

        public static ref CombatArea.Data Area(CombatArea area) =>
            ref Entities.GetComponentDataRW<AreaState>(AreaEntity[area]).ValueRW.value;

        // Copy-out at the end of a step. A bolt deleted during its step has already handed its state back in Unbind.
        public static void Store(CombatProjectile bolt, ref CombatProjectile.Data state)
        {
            if (!Alive || !BoltEntity.TryGetValue(bolt, out var entity)) return;
            var stored = Entities.GetComponentData<BoltState>(entity);
            if (!stored.working) return;
            state = stored.value;
            Entities.SetComponentData(entity, new BoltState { value = stored.value, working = false });
        }

        public static void Store(CombatArea area, ref CombatArea.Data state)
        {
            if (!Alive || !AreaEntity.TryGetValue(area, out var entity)) return;
            var stored = Entities.GetComponentData<AreaState>(entity);
            if (!stored.working) return;
            state = stored.value;
            Entities.SetComponentData(entity, new AreaState { value = stored.value, working = false });
        }

        // From OnDisable. A bolt deleted mid-step hands its working copy back to currentState before its entity goes.
        public static void Unbind(CombatProjectile bolt, ref CombatProjectile.Data state)
        {
            if (!BoltEntity.TryGetValue(bolt, out var entity)) return;
            BoltEntity.Remove(bolt);
            BoltOf.Remove(entity);
            if (!Alive || !Entities.Exists(entity)) return;
            var stored = Entities.GetComponentData<BoltState>(entity);
            if (stored.working) state = stored.value;
            Entities.DestroyEntity(entity);
        }

        public static void Unbind(CombatArea area, ref CombatArea.Data state)
        {
            if (!AreaEntity.TryGetValue(area, out var entity)) return;
            AreaEntity.Remove(area);
            AreaOf.Remove(entity);
            if (!Alive || !Entities.Exists(entity)) return;
            var stored = Entities.GetComponentData<AreaState>(entity);
            if (stored.working) state = stored.value;
            Entities.DestroyEntity(entity);
        }

        // For code that removes an area from Instances without a GameObject lifecycle (Edit Mode checks). The state is dropped.
        public static void Unbind(CombatArea area)
        {
            var discarded = default(CombatArea.Data);
            Unbind(area, ref discarded);
        }

        // The bolts that step this tick, in objectId order. Stepping and the overflow abort read this list.
        public static void GatherBolts(ICombatNetwork network)
        {
            _ = Entities; // Ensures the query exists for this world.
            _boltCount = 0;
            if (!Alive) return;
            using var entities = _boltQuery.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < entities.Length; i++)
            {
                if (!BoltOf.TryGetValue(entities[i], out var bolt) || !bolt || !bolt.Stepped(network)) continue;
                if (_boltCount >= BoltOrder.Length) throw new InvalidOperationException("Bolt world cap exceeded.");
                int at = _boltCount++;
                while (at > 0 && (uint)BoltOrder[at - 1].id.objectId > (uint)bolt.id.objectId)
                {
                    BoltOrder[at] = BoltOrder[at - 1];
                    at--;
                }
                BoltOrder[at] = bolt;
            }
        }

        public static void GatherAreas(ICombatNetwork network)
        {
            _ = Entities; // Ensures the query exists for this world.
            _areaCount = 0;
            if (!Alive) return;
            using var entities = _areaQuery.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < entities.Length; i++)
            {
                if (!AreaOf.TryGetValue(entities[i], out var area) || !area || !area.Stepped(network)) continue;
                if (_areaCount >= AreaOrder.Length) throw new InvalidOperationException("Area world cap exceeded.");
                int at = _areaCount++;
                while (at > 0 && (uint)AreaOrder[at - 1].id.objectId > (uint)area.id.objectId)
                {
                    AreaOrder[at] = AreaOrder[at - 1];
                    at--;
                }
                AreaOrder[at] = area;
            }
        }

        public static void StepBolts(CombatWorld world, float delta)
        {
            for (int i = 0; i < _boltCount; i++)
                if (BoltOrder[i] && BoltOrder[i].isActiveAndEnabled) BoltOrder[i].Step(world, delta);
        }

        public static void StepAreas(CombatWorld world, ulong tick)
        {
            for (int i = 0; i < _areaCount; i++)
                if (AreaOrder[i] && AreaOrder[i].isActiveAndEnabled) AreaOrder[i].Step(world, tick);
        }

        // Overflow: every gathered bolt and area is aborted, shots first, as the golden was recorded.
        public static void AbortGathered(CombatWorld world)
        {
            for (int i = 0; i < _boltCount; i++)
                if (BoltOrder[i]) BoltOrder[i].Abort(world);
            for (int i = 0; i < _areaCount; i++)
                if (AreaOrder[i]) AreaOrder[i].Abort(world);
        }

        // Drops every bolt and area entity and the registries that point at them. CombatEcs calls this when it drops the world.
        public static void Reset()
        {
            if (Alive)
            {
                var manager = CombatEcs.Manager;
                manager.DestroyEntity(manager.CreateEntityQuery(typeof(BoltState)));
                manager.DestroyEntity(manager.CreateEntityQuery(typeof(AreaState)));
            }
            Forget();
        }

        static void Forget()
        {
            BoltEntity.Clear();
            BoltOf.Clear();
            AreaEntity.Clear();
            AreaOf.Clear();
            Array.Clear(BoltOrder, 0, BoltOrder.Length);
            Array.Clear(AreaOrder, 0, AreaOrder.Length);
            _boltCount = 0;
            _areaCount = 0;
        }

        static Entity EnsureBolt(CombatProjectile bolt)
        {
            var manager = Entities;
            if (BoltEntity.TryGetValue(bolt, out var entity)) return entity;
            entity = manager.CreateEntity(typeof(BoltState));
            BoltEntity.Add(bolt, entity);
            BoltOf.Add(entity, bolt);
            return entity;
        }

        static Entity EnsureArea(CombatArea area)
        {
            var manager = Entities;
            if (AreaEntity.TryGetValue(area, out var entity)) return entity;
            entity = manager.CreateEntity(typeof(AreaState));
            AreaEntity.Add(area, entity);
            AreaOf.Add(entity, area);
            return entity;
        }
    }
}
