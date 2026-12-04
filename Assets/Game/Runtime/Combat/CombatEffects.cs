using Unity.Entities;
using UnityEngine;

namespace CapsuleGame.Combat
{
    // One damage hit of a step. It is unmanaged, so it lives in the step entity's buffer (CombatStepWorld.Hits). The actors
    // it refers to are kept beside the buffer by CombatWorld: a disabled actor stays a target until its step ends, and the
    // actor registry no longer lists it.
    public struct CombatHit : IBufferElementData
    {
        public ActorKey sourceKey,targetKey;
        public uint activation;
        public AbilityId ability;
        public AbilityDefinitionId definition;
        public ModifierId modifier;
        public uint pulse;
        public byte emission,pass;
        public int damage,slow,stun;
        public Vector3 knock;
    }
    public static class CombatEffects
    {
        public static int Apply(ref CombatState target,int damage,int slow,int stun,Vector3 knock,ulong tick)
        {
            if(!target.Alive||damage<0)return 0;
            int absorbed=Mathf.Min(target.shield,damage);
            target.shield-=absorbed;
            int lost=Mathf.Min(target.health,damage-absorbed);
            target.health-=lost;
            target.damageReceived+=(uint)(absorbed+lost);
            if(target.hasShield&&absorbed+lost>0)
                target.shieldRechargeAt=tick+(ulong)(CombatContract.ShieldDelayTicks+CombatContract.ShieldPointTicks);
            if(target.health==0)
            {
                target.deaths++;
                target.respawnAt=tick+CombatContract.RespawnTicks;
                target.shieldRechargeAt=0;
                target.slowUntil=target.stunUntil=target.silenceUntil=target.bindUntil=0;
                ModifierEffects.ClearDot(ref target);
                AbilitySimulation.Cancel(ref target,tick,false);
                target.external=Vector3.zero;
            }
            else
            {
                if(slow>0)target.slowUntil=System.Math.Max(target.slowUntil,tick+1+(ulong)slow);
                if(stun>0)target.stunUntil=System.Math.Max(target.stunUntil,tick+1+(ulong)stun);
                if(knock.sqrMagnitude>0)target.external=Vector3.ClampMagnitude(target.external+new Vector3(knock.x,0,knock.z),CombatContract.KnockSpeed);
            }
            return absorbed+lost;
        }
    }
}
