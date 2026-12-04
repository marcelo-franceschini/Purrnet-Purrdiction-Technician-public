using Unity.Entities;

namespace CapsuleGame.Combat
{
    // A phase of one combat step. CombatStepWorld runs the phases in the order it created them. Each phase reads the step input
    // from the step entity and works over the actors' components, the shots and the hit buffer.
    public abstract partial class CombatPhaseSystem : SystemBase
    {
        public CombatWorld Owner;
    }

    [DisableAutoCreation]
    public partial class CombatBeginSystem : CombatPhaseSystem
    {
        protected override void OnUpdate() => CombatPhases.Begin(Owner);
    }

    // Melee and ray phases of every gathered actor, in objectId order.
    [DisableAutoCreation]
    public partial class CombatActorSystem : CombatPhaseSystem
    {
        protected override void OnUpdate()
        {
            var input = SystemAPI.GetSingleton<CombatStepInput>();
            CombatPhases.Actors(Owner, input.tick);
        }
    }

    // Bolts and areas, in objectId order. Their hits land in the hit buffer.
    [DisableAutoCreation]
    public partial class CombatShotSystem : CombatPhaseSystem
    {
        protected override void OnUpdate()
        {
            var input = SystemAPI.GetSingleton<CombatStepInput>();
            CombatPhases.Shots(Owner, input.tick, input.dt);
        }
    }

    // Deduplicates the hit buffer, applies it, or aborts the step when the hits overflowed.
    [DisableAutoCreation]
    public partial class CombatHitSystem : CombatPhaseSystem
    {
        protected override void OnUpdate()
        {
            var input = SystemAPI.GetSingleton<CombatStepInput>();
            CombatPhases.Hits(Owner, input.tick);
        }
    }

    // Damage over time of every gathered actor, then the query work of the pass.
    [DisableAutoCreation]
    public partial class CombatDamageOverTimeSystem : CombatPhaseSystem
    {
        protected override void OnUpdate()
        {
            var input = SystemAPI.GetSingleton<CombatStepInput>();
            CombatPhases.DamageOverTime(Owner, input.tick);
        }
    }
}
