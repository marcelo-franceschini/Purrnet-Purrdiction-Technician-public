using System;
using UnityEngine;

namespace CapsuleGame.Combat
{
    [CreateAssetMenu(menuName="Capsule Game/Ability Motion Profile")]
    public sealed class AbilityMotionProfile : ScriptableObject
    {
        // Normalized forward displacement, sampled uniformly. Runtime installs a private copy.
        public float[] progress = { 0, 1 };
        public string sourceClipGuid;
        public void Validate()
        {
            if(progress==null||progress.Length<2||progress.Length>121||progress[0]!=0||progress[progress.Length-1]!=1)
                throw new InvalidOperationException("Motion needs 2..121 samples, from exactly zero to one.");
            for(int i=0;i<progress.Length;i++)
                if(!float.IsFinite(progress[i])||progress[i]<0||progress[i]>1||i>0&&progress[i]<progress[i-1])
                    throw new InvalidOperationException("Motion must be finite, forward-only and normalized.");
        }
    }
}
