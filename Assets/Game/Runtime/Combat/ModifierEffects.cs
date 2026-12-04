using System;
using UnityEngine;

namespace CapsuleGame.Combat
{
    // All clocks are rollback state. Selection never becomes a damage claim.
    public static class ModifierEffects
    {
        public static void Apply(ref CombatState target,ModifierId modifier,ActorKey source,ulong tick)
        {
            if(!target.Alive)return;
            switch(modifier)
            {
                case ModifierId.Slow:target.slowUntil=Math.Max(target.slowUntil,tick+1+CombatContract.SlowTicks);break;
                case ModifierId.Stun:target.stunUntil=Math.Max(target.stunUntil,tick+1+CombatContract.StunTicks);break;
                case ModifierId.Silence:target.silenceUntil=Math.Max(target.silenceUntil,tick+1+CombatContract.SilenceTicks);break;
                case ModifierId.Bind:target.bindUntil=Math.Max(target.bindUntil,tick+1+CombatContract.BindTicks);break;
                case ModifierId.DamageOverTime:
                    if(target.dotNextTick==0||tick>target.dotUntil)target.dotNextTick=tick+CombatContract.DotInterval;
                    target.dotUntil=Math.Max(target.dotUntil,tick+CombatContract.DotTicks);
                    target.dotSource=source;
                    break;
            }
        }
        public static int TickDot(ref CombatState target,ulong tick,out ActorKey source)
        {
            source=target.dotSource;
            if(target.dotNextTick==0)return 0;
            if(!target.Alive)
            {
                ClearDot(ref target);
                return 0;
            }
            int applied=0;
            // Three due pulses is the maximum unrefreshed window. Normal simulation
            // visits each tick; this bounded catch-up also handles skipped test ticks.
            for(int n=0;n<3&&target.dotNextTick>0&&target.dotNextTick<=tick&&target.dotNextTick<=target.dotUntil&&target.Alive;n++)
            {
                target.dotNextTick+=CombatContract.DotInterval;
                applied+=CombatEffects.Apply(ref target,CombatContract.DotDamage,0,0,Vector3.zero,tick);
            }
            // Keep the next deadline through the entire refresh window, including
            // the gap after its last currently due pulse.
            if(tick>target.dotUntil)ClearDot(ref target);
            return applied;
        }
        public static void ClearDot(ref CombatState target)
        {
            target.dotNextTick=target.dotUntil=0;
            target.dotSource=default;
        }
    }
}
