using UnityEngine;

namespace CapsuleGame.Combat
{
    // The shot entry points that the shot rules and the checks call. The phases themselves are in CombatPhases.
    public sealed partial class CombatWorld
    {
        public void SpawnPending(CombatActor actor) => CombatPhases.SpawnPending(this, actor);

        public void OverlapAttack(CombatActor source, ActorKey sourceKey, uint activation, AbilityId ability, CombatShape shape, int damage, int slow,
            bool deduplicate, ModifierId modifier = ModifierId.None, uint pulse = 0, AbilityDefinitionId definition = AbilityDefinitionId.None) =>
            CombatPhases.OverlapAttack(this, source, sourceKey, activation, ability, shape, damage, slow, deduplicate, modifier, pulse, definition);

        public bool OverlapAttackLedger(CombatActor source, ActorKey sourceKey, uint activation, AbilityId ability, CombatShape shape, int damage, int slow,
            bool deduplicate, ref VictimSet victims, ModifierId modifier = ModifierId.None, uint pulse = 0,
            AbilityDefinitionId definition = AbilityDefinitionId.None) =>
            CombatPhases.OverlapAttackLedger(this, source, sourceKey, activation, ability, shape, damage, slow, deduplicate, ref victims, modifier, pulse,
                definition);

        public void AddHit(CombatActor source, ActorKey sourceKey, uint activation, AbilityId ability, CombatActor target, int damage, int slow, int stun,
            Vector3 knock, ModifierId modifier = ModifierId.None, uint pulse = 0, AbilityDefinitionId definition = AbilityDefinitionId.None, byte emission = 0,
            byte pass = 0) =>
            CombatPhases.AddHit(source, sourceKey, activation, ability, target, damage, slow, stun, knock, modifier, pulse, definition, emission, pass);
    }
}
