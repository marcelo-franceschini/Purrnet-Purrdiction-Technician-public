using UnityEngine;

namespace CapsuleGame.Combat
{
    // The area step over its ECS working copy (AreaState). This is the body of CombatArea's former StepEntity, unchanged except
    // that the area is an argument: the GameObject supplies its transform and its deletion. CombatArea.Step runs it between the
    // Load and the Store of the working copy.
    public static class CombatAreaRules
    {
        public static void Step(CombatWorld world, CombatArea area, ulong tick)
        {
            var transform = area.transform;
            ref var s = ref CombatShotWorld.Area(area);
            if (!s.initialized)
                return;
            var source = world.FindActor(s.source.id);
            var definition = AbilityDefinitions.AreaDefinition(s.definition);
            if (!source || !s.CanContinue(source.Key, source.State.Alive))
            {
                s.initialized = false;
                world.Delete(area);
                return;
            }
            if (s.stepped && tick <= s.lastStepTick)
                return;
            if (definition.Area == AreaMode.Sustained &&
                (source.State.phase != CastPhase.Channel || source.State.activations != s.activation || source.State.definition != s.definition))
            {
                s.initialized = false;
                world.Delete(area);
                return;
            }
            if (definition.Area == AreaMode.Sustained && definition.followSpeed > 0)
            {
                var next = Vector3.MoveTowards(transform.position, source.State.aim, definition.followSpeed / ControllerContract.TickRate);
                if (AbilitySimulation.ValidPlacement(source.Position, next, definition.spec.range))
                    transform.position = next;
            }
            if (definition.Area == AreaMode.Trap && !s.triggered && tick >= s.nextPulse && tick < s.expires)
            {
                s.nextPulse = tick + (ulong)definition.spec.pulse;
                if (world.AreaTrigger(source, transform.position + Vector3.up, out var failure))
                {
                    s.triggered = true;
                    s.detonate = tick + 6;
                }
                if (failure != CombatFailure.None)
                {
                    s.initialized = false;
                    world.Trace(source, s.activation, definition.spec.id, CombatArea.ShapeOf(s, transform.position), default, failure, sourceKey: s.source,
                        definition: s.definition);
                    world.Delete(area);
                    return;
                }
            }
            bool emit = s.Advance(tick);
            if (emit && definition.Area == AreaMode.Sustained)
            {
                if (source.State.mana < definition.spec.cost)
                {
                    AbilitySimulation.Cancel(ref source.State, tick);
                    AbilitySimulation.Reject(ref source.State, CombatFailure.Resource);
                    s.initialized = false;
                    world.Delete(area);
                    return;
                }
                source.State.mana -= definition.spec.cost;
                source.State.pulses++;
            }
            if (emit && !world.OverlapAttackLedger(source, s.source, s.activation, definition.spec.id, CombatArea.ShapeOf(s, transform.position),
                definition.spec.damage, 0, definition.Area == AreaMode.Ring, ref s.victims, s.modifier, s.pulse, s.definition))
                s.initialized = false;
            if (!s.initialized)
                world.Delete(area);
        }
    }
}
