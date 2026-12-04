using UnityEngine;

namespace CapsuleGame.Combat
{
    // The delivery entry points: segments, homing, traps and melee. The bodies are in CombatPhases. The names stay here because
    // the shot rules, the checks and the reflection in the checks call them on CombatWorld.
    public sealed partial class CombatWorld
    {
        public int SegmentAttack(CombatActor source, ActorKey sourceKey, uint activation, AbilityDefinition definition, CombatShape shape, int damage,
            ModifierId modifier, ref VictimSet victims, out CombatContact blocker, out CombatFailure failure, uint pulse = 0, byte emission = 0,
            byte pass = 0, double history = -1, Vector3 knock = default) =>
            CombatPhases.SegmentAttack(this, source, sourceKey, activation, definition, shape, damage, modifier, ref victims, out blocker, out failure,
                pulse, emission, pass, history, knock);

        public ActorKey HomingTarget(CombatActor source, Vector3 origin, Vector3 direction, out CombatFailure failure) =>
            CombatPhases.HomingTarget(source, origin, direction, out failure);

        public bool AreaTrigger(CombatActor source, Vector3 center, out CombatFailure failure) => CombatPhases.AreaTrigger(this, source, center, out failure);

        void MeleeAttack(CombatActor actor, ulong tick) => CombatPhases.Melee(this, actor, tick);
    }
}
