namespace CapsuleGame.Combat
{
    // Local hardware/UI ownership only; no gameplay authority. A captured gesture cannot
    // escape a panel, change weapons mid-hold or turn focus loss into a charged release.
    public sealed class CombatGestureGate
    {
        bool _left,_blockLeft=true;
        public bool Press {get;private set;}
        public bool Release {get;private set;}
        public bool Held {get;private set;}
        public void Sample(bool left,bool overUi,bool blocked,bool changedWeapon)
        {
            Press=Release=false;
            if(!left&&!_left)_blockLeft=false;
            bool wasHeld=Held;
            if(blocked)_blockLeft=true;
            else if(overUi)_blockLeft|=left||_left;
            if(changedWeapon&&_left)_blockLeft=true;
            Press=left&&!_left&&!_blockLeft&&!overUi&&!blocked;
            Release=!left&&_left&&wasHeld&&!_blockLeft&&!overUi&&!blocked&&!changedWeapon;
            Held=left&&!_blockLeft&&!overUi&&!blocked;
            _left=left;
            if(!left&&!blocked)_blockLeft=false;
        }
    }
}
