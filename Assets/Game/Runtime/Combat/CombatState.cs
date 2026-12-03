using PurrNet.Packing;
using UnityEngine;

namespace CapsuleGame.Combat
{
    [System.Serializable]
    public struct ActorKey : IPackedAuto
    {
        public uint id, life;
        public bool Same(ActorKey b) => id==b.id && life==b.life;
    }
    [System.Serializable]
    public struct CombatCommand : IPackedAuto
    {
        public uint sequence, life;
        public ulong tick;
        public AbilityId ability;
        public AbilityDefinitionId definition;
        public TriggerKind trigger;
        public ModifierId modifier;
        public Vector3 point;
        public bool validAim;
    }
    [System.Serializable]
    public struct CombatInput : IPackedAuto
    {
        public byte count;
        public CombatCommand a,b,c,d;
        public bool channelHeld, chargeHeld, validAim;
        public Vector3 point;
        public CombatCommand Get(int i) => i==0?a:i==1?b:i==2?c:d;
        public void Set(int i,CombatCommand value)
        {
            if(i==0)a=value;
            else if(i==1)b=value;
            else if(i==2)c=value;
            else d=value;
        }
        public static CombatInput Sanitize(CombatInput input)
        {
            if(input.count>CombatContract.MaxCommands) return default;
            input.validAim &= CombatContract.Finite(input.point);
            if(!input.validAim) input.point=default;
            for(int i=0;i<input.count;i++)
            {
                var c=input.Get(i);
                c.validAim &= CombatContract.Finite(c.point);
                if(!c.validAim)c.point=default;
                input.Set(i,c);
            }
            return input;
        }
    }
    [System.Serializable]
    public struct AbilityCooldowns : IPackedAuto
    {
        public ulong strike,bolt,ray,ground,channel,charge;
        public ulong Get(AbilityId id) => id switch
        {
            AbilityId.Strike=>strike,
            AbilityId.Bolt=>bolt,
            AbilityId.Ray=>ray,
            AbilityId.GroundBox=>ground,
            AbilityId.Channel=>channel,
            AbilityId.Charge=>charge,
            _=>ulong.MaxValue
        };
        public void Set(AbilityId id,ulong value)
        {
            switch(id)
            {
                case AbilityId.Strike:strike=value;break;
                case AbilityId.Bolt:bolt=value;break;
                case AbilityId.Ray:ray=value;break;
                case AbilityId.GroundBox:ground=value;break;
                case AbilityId.Channel:channel=value;break;
                case AbilityId.Charge:charge=value;break;
            }
        }
    }
    [System.Serializable]
    public struct CombatState : IPackedAuto, IDuplicate<CombatState>
    {
        public bool initialized, pending, hasAnchor, hasBuffered,hasShield;
        public uint life, consumed, activations, rejections, hits, pulses, damageDealt, damageReceived, deaths;
        public int health,mana,shield,regen,missing;
        public ulong lifeStart,respawnAt,shieldRechargeAt,slowUntil,stunUntil,phaseUntil,startTick,nextPulse;
        public ulong silenceUntil,bindUntil,dotUntil,dotNextTick;
        public ActorKey dotSource;
        public AbilityId ability,equipped;
        public AbilityDefinitionId definition,equippedDefinition;
        public ModifierId selectedModifier,castModifier;
        public CastPhase phase;
        public CombatFailure lastFailure;
        public AbilityCooldowns cooldowns;
        public AbilityTally accepted;
        public CombatCommand buffered;
        public Vector3 aim,direction,lastAnchor,external,castOrigin,skillDisplacement;
        public double lagTick;
        public int pendingDamage;
        public VictimSet victims;
        public bool Alive => initialized&&health>0;
        public static CombatState Initial(bool playerShield=false) => new CombatState {initialized=true,life=1,health=CombatContract.Health,mana=CombatContract
            .Mana,equipped=AbilityId.Bolt,hasShield=playerShield,shield=playerShield?CombatContract.Shield:0};
        public CombatState Duplicate()=>this;
        public void Dispose(){}
        public bool HasVictim(ActorKey key)=>victims.Contains(key);
        public bool AddVictim(ActorKey key)=>victims.Add(key);
        public void ClearVictims()=>victims=default;
    }
    [System.Serializable]
    public struct AbilityTally : IPackedAuto
    {
        public uint strike,bolt,ray,ground,channel,charge;
        public uint Get(AbilityId id)=>id switch
        {
            AbilityId.Strike=>strike,
            AbilityId.Bolt=>bolt,
            AbilityId.Ray=>ray,
            AbilityId.GroundBox=>ground,
            AbilityId.Channel=>channel,
            AbilityId.Charge=>charge,
            _=>0
        };
        public void Add(AbilityId id)
        {
            switch(id)
            {
                case AbilityId.Strike:strike++;break;
                case AbilityId.Bolt:bolt++;break;
                case AbilityId.Ray:ray++;break;
                case AbilityId.GroundBox:ground++;break;
                case AbilityId.Channel:channel++;break;
                case AbilityId.Charge:charge++;break;
            }
        }
    }
    // Fixed value storage: history/view copies own their hit ledger without pooled aliases.
    [System.Serializable]
    public struct VictimSet : IPackedAuto
    {
        public byte count;
        public ulong a,b,c,d,e,f,g,h,i,j,k,l,m,n,o,p;
        public ulong Get(int at)=>at switch
        {
            0=>a,
            1=>b,
            2=>c,
            3=>d,
            4=>e,
            5=>f,
            6=>g,
            7=>h,
            8=>i,
            9=>j,
            10=>k,
            11=>l,
            12=>m,
            13=>n,
            14=>o,
            15=>p,
            _=>0
        };
        public bool Contains(ActorKey key)
        {
            ulong value=((ulong)key.life<<32)|key.id;
            for(int at=0;at<count;at++)if(Get(at)==value)return true;
            return false;
        }
        public bool Add(ActorKey key)
        {
            if(count>=16||Contains(key))return false;
            ulong value=((ulong)key.life<<32)|key.id;
            switch(count++)
            {
                case 0:a=value;break;
                case 1:b=value;break;
                case 2:c=value;break;
                case 3:d=value;break;
                case 4:e=value;break;
                case 5:f=value;break;
                case 6:g=value;break;
                case 7:h=value;break;
                case 8:i=value;break;
                case 9:j=value;break;
                case 10:k=value;break;
                case 11:l=value;break;
                case 12:m=value;break;
                case 13:n=value;break;
                case 14:o=value;break;
                case 15:p=value;break;
            }
            return true;
        }
    }
    public struct MovementConstraint
    {
        public bool enabled,blockActions;
        public float speedScale;
        public Vector3 external;
        public Vector3 skillDisplacement;
        public Vector3 facing;
    }
}
