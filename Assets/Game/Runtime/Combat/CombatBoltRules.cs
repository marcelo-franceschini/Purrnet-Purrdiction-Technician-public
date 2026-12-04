using UnityEngine;

namespace CapsuleGame.Combat
{
    // The projectile step over its ECS working copy (BoltState). This is the body of CombatProjectile's former StepEntity,
    // Fail and Finish, unchanged except that the bolt is an argument: the GameObject supplies its transform and its deletion.
    // CombatProjectile.Step runs it between the Load and the Store of the working copy.
    public static class CombatBoltRules
    {
        public static void Step(CombatWorld world, CombatProjectile bolt, float delta)
        {
            var transform = bolt.transform;
            ref var s = ref CombatShotWorld.Bolt(bolt);
            if (!s.BeginTick(bolt.Network.LocalTickInContext))
                return;
            var source = world.FindActor(s.source.id);
            if (!source)
            {
                s.initialized = false;
                world.Delete(bolt);
                return;
            }
            var d = AbilityDefinitions.Get(s.ability, s.definition);
            var spec = d.spec;
            if (!float.IsFinite(delta) || delta <= 0 || delta > .1f || !CombatContract.Finite(transform.position) ||
                !CombatContract.Finite(s.direction) || !CombatContract.Finite(s.velocity) || !float.IsFinite(s.travelled) || s.travelled < 0)
            {
                Fail(world, bolt, source, CombatFailure.Malformed);
                return;
            }
            if (s.left-- <= 0)
            {
                Finish(world, bolt, source, d, d.projectileMotion == ProjectileMotion.Ballistic);
                return;
            }
            if (d.projectileMotion == ProjectileMotion.Returning && (!source.State.Alive || !source.Key.Same(s.source)))
            {
                Finish(world, bolt, source, d, false);
                return;
            }
            if (d.projectileMotion == ProjectileMotion.Homing)
            {
                if (!s.targetAssigned)
                {
                    s.target = world.HomingTarget(source, transform.position, s.direction, out var failure);
                    s.targetAssigned = true;
                    s.hasTarget = s.target.life != 0;
                    if (failure != CombatFailure.None)
                    {
                        Fail(world, bolt, source, failure);
                        return;
                    }
                }
                if (s.hasTarget)
                {
                    var target = world.FindActor(s.target.id);
                    if (!target || !target.State.Alive || !target.Key.Same(s.target) || !CombatContract.CanTarget(source, target)) s.hasTarget = false;
                    else
                    {
                        var desired = target.Position + Vector3.up - transform.position;
                        if (desired.sqrMagnitude > .000001f)
                            s.direction = Vector3.RotateTowards(s.direction, desired.normalized, d.turnDegrees * Mathf.Deg2Rad * delta, 0).normalized;
                    }
                }
            }
            Vector3 ballisticEnd = default;
            float remaining = spec.speed * delta;
            if (d.projectileMotion == ProjectileMotion.Ballistic)
            {
                ballisticEnd = CombatProjectile.BallisticPosition(transform.position, s.velocity, delta);
                s.velocity += Vector3.down * 20 * delta;
                remaining = Vector3.Distance(transform.position, ballisticEnd);
                s.direction = (ballisticEnd - transform.position).normalized;
            }
            remaining = Mathf.Min(remaining, d.TravelLimit - s.travelled);
            if (remaining <= .000001f)
            {
                Finish(world, bolt, source, d, d.projectileMotion == ProjectileMotion.Ballistic);
                return;
            }
            for (int segment = 0; segment < 3 && remaining > .000001f; segment++)
            {
                if (d.projectileMotion == ProjectileMotion.Returning)
                {
                    if (s.pass == 0 && s.travelled >= 8 - .00001f) s.BeginReturn();
                    if (s.pass == 1)
                    {
                        Vector3 home = source.Position + Vector3.up - transform.position;
                        if (home.sqrMagnitude <= .25f)
                        {
                            Finish(world, bolt, source, d, false);
                            return;
                        }
                        s.direction = home.normalized;
                        remaining = Mathf.Min(remaining, home.magnitude);
                    }
                }
                float distance = remaining;
                if (d.projectileMotion == ProjectileMotion.Returning && s.pass == 0) distance = Mathf.Min(distance, 8 - s.travelled);
                var shape = CombatShape.Ray(transform.position, transform.position + s.direction * distance, spec.radius);
                CombatContact blocker;
                CombatFailure failure;
                if (d.projectileMotion == ProjectileMotion.Ballistic)
                {
                    int count = CombatQueries.Query(shape, source, bolt.Network, -1, out failure);
                    blocker = default;
                    for (int i = 0; i < count; i++) if (CombatQueries.Contact(i).world)
                    {
                        blocker = CombatQueries.Contact(i);
                        break;
                    }
                }
                else world.SegmentAttack(source, s.source, s.activation, d, shape, s.damage, s.modifier, ref s.victims,
                    out blocker, out failure, pulse: s.pulse, emission: s.emission, pass: s.pass,
                    knock: s.fullCharge ? s.direction * CombatContract.KnockSpeed : Vector3.zero);
                if (failure != CombatFailure.None)
                {
                    Fail(world, bolt, source, failure);
                    return;
                }
                float moved = blocker.collider ? Mathf.Clamp(blocker.distance, 0, distance) : distance;
                transform.position = shape.origin + s.direction * moved;
                s.travelled += moved;
                remaining -= moved;
                if (blocker.collider)
                {
                    if (d.projectileMotion == ProjectileMotion.Ballistic)
                    {
                        Finish(world, bolt, source, d, true);
                        return;
                    }
                    if (blocker.world && d.projectileMotion == ProjectileMotion.Ricochet && s.bounces < 2 &&
                        blocker.normal.sqrMagnitude > .5f && moved > .00001f)
                    {
                        s.bounces++;
                        s.direction = Vector3.Reflect(s.direction, blocker.normal).normalized;
                        float separation = Mathf.Min(.002f, remaining);
                        transform.position += blocker.normal * separation;
                        s.travelled += separation;
                        remaining -= separation;
                        continue;
                    }
                    if (blocker.world && d.projectileMotion == ProjectileMotion.Returning && s.BeginReturn())
                    {
                        float separation = Mathf.Min(.002f, Mathf.Min(moved, remaining));
                        transform.position -= s.direction * separation;
                        s.travelled += separation;
                        remaining -= separation;
                        continue;
                    }
                    Finish(world, bolt, source, d, false);
                    return;
                }
                if (d.projectileMotion == ProjectileMotion.Returning && s.pass == 0 && s.travelled >= 8 - .00001f)
                {
                    s.BeginReturn();
                    continue;
                }
                break;
            }
            if (s.left == 0 || s.travelled >= d.TravelLimit - .000001f)
                Finish(world, bolt, source, d, d.projectileMotion == ProjectileMotion.Ballistic);
        }

        static void Fail(CombatWorld world, CombatProjectile bolt, CombatActor source, CombatFailure failure)
        {
            ref var s = ref CombatShotWorld.Bolt(bolt);
            world.Trace(source, s.activation, s.ability, CombatShape.Ray(bolt.transform.position, bolt.transform.position), default, failure,
                sourceKey: s.source, definition: s.definition, pulse: s.pulse, emission: s.emission, pass: s.pass);
            s.initialized = false;
            world.Delete(bolt);
        }

        static void Finish(CombatWorld world, CombatProjectile bolt, CombatActor source, AbilityDefinition d, bool explode)
        {
            ref var s = ref CombatShotWorld.Bolt(bolt);
            if (!s.initialized) return;
            s.initialized = false;
            if (explode) world.OverlapAttack(source, s.source, s.activation, s.ability, CombatShape.Cylinder(bolt.transform.position, 2, 2), s.damage, 0, false,
                s.modifier, pulse: s.pulse, definition: s.definition);
            world.Delete(bolt);
        }
    }
}
