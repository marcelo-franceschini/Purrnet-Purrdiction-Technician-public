using System;
using UnityEngine;

namespace CapsuleGame.Combat
{
    [CreateAssetMenu(menuName="Capsule Game/Ability Catalogue")]
    public sealed class AbilityCatalogue : ScriptableObject
    {
        public AbilitySpec[] definitions;
        public bool includeExamples;
        public AbilityMotionProfile lungeMotion;
        public void Validate()
        {
            if(lungeMotion)lungeMotion.Validate();
            if(definitions==null || definitions.Length!=6) throw new InvalidOperationException("Catalogue must define six stable primary ability IDs.");
            for(int i=0;i<definitions.Length;i++)
            {
                var d=definitions[i];
                if((int)d.id!=i+1 || d.damage<0 || d.damage>1000 || d.cost<0 || d.cost>CombatContract.Mana ||
                    d.cooldown<1 || d.cooldown>36000 || d.windup<0 || d.windup>3600 || d.active<0 || d.active>3600 ||
                    d.recovery<0 || d.recovery>3600 || d.duration<0 || d.duration>3600 || d.pulse<0 || d.pulse>3600 ||
                    !float.IsFinite(d.range)||d.range<0||d.range>100 || !float.IsFinite(d.radius)||d.radius<0||d.radius>10 ||
                    !float.IsFinite(d.speed)||d.speed<0||d.speed>100 || !CombatContract.Finite(d.halfExtents) ||
                    d.halfExtents.x<0||d.halfExtents.y<0||d.halfExtents.z<0)
                    throw new InvalidOperationException($"Invalid combat definition {i+1}.");
                if((d.id==AbilityId.Bolt||d.id==AbilityId.Charge)&&(d.speed<=0||d.radius<=0||d.range<=0||d.duration<=0))
                    throw new InvalidOperationException("Projectile geometry/lifetime must be positive.");
                if((d.id==AbilityId.Strike||d.id==AbilityId.GroundBox)&&
                    (d.halfExtents.x<=0||d.halfExtents.y<=0||d.halfExtents.z<=0)) throw new InvalidOperationException("Box extents must be positive.");
                if(d.id==AbilityId.Strike&&d.active<=0 || d.id==AbilityId.Channel&&(d.pulse<=0||d.duration<=0||d.range<=0||d.radius<=0))
                    throw new InvalidOperationException("Active/pulse window is invalid.");
                if(d.id==AbilityId.Charge&&d.damage<10 || d.id==AbilityId.Ray&&d.range<=0)
                    throw new InvalidOperationException("Charge/ray bounds invalid.");
            }
        }
    }
}
