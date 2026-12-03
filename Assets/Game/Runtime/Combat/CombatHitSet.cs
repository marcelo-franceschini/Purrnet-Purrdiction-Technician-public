using System;

namespace CapsuleGame.Combat
{
    // Per-pass scratch only: no Unity references, allocations or network state.
    public sealed class CombatHitSet
    {
        public enum Result { Added, Duplicate, Full }
        const int Capacity=CombatContract.HitBudget*2;
        struct Key
        {
            public ActorKey source,target;
            public uint activation,pulse;
            public AbilityId ability;
            public AbilityDefinitionId definition;
            public byte emission,pass;
            public bool Same(Key other)=>source.Same(other.source)&&target.Same(other.target)&&activation==other.activation&&pulse==other.pulse&&ability==other
                .ability&&definition==other.definition&&emission==other.emission&&pass==other.pass;
        }
        readonly Key[] _keys=new Key[Capacity];
        readonly uint[] _stamps=new uint[Capacity];
        uint _generation=1;
        public CombatHitSet()
        {
            if((Capacity&(Capacity-1))!=0)throw new InvalidOperationException("Hit set capacity must be a power of two.");
        }
        public void Begin()
        {
            if(unchecked(++_generation)==0)
            {
                Array.Clear(_stamps,0,_stamps.Length);
                _generation=1;
            }
        }
        public Result Add(in CombatHit hit)
        {
            var key=new Key{source=hit.sourceKey,target=hit.targetKey,activation=hit.activation,pulse=hit.pulse,ability=hit.ability,definition=hit.definition,
                emission=hit.emission,pass=hit.pass};
            uint hash=unchecked(key.source.id*73856093u^key.source.life*19349663u^key.target.id*83492791u^key.target.life*2654435761u^key
                .activation*16777619u^key.pulse*2166136261u^(uint)key.ability);
            hash^=unchecked((uint)key.definition*31337u^(uint)key.emission*83492791u^(uint)key.pass*19349663u);
            int index=(int)(hash&(Capacity-1));
            for(int n=0;n<Capacity;n++,index=(index+1)&(Capacity-1))
            {
                if(_stamps[index]!=_generation)
                {
                    _stamps[index]=_generation;
                    _keys[index]=key;
                    return Result.Added;
                }
                if(_keys[index].Same(key))return Result.Duplicate;
            }
            return Result.Full;
        }
    }
}
