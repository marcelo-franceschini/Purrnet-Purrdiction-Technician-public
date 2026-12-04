#if UNITY_EDITOR
using PurrNet.Prediction;
using UnityEngine;

namespace CapsuleGame.Combat
{
    // Editor-only integration fixture. Removed from the saved lab after the phase gate.
    public sealed class CombatPhaseProbe : PredictedIdentity<CombatPhaseProbe.Data>
    {
        public struct Data : IPredictedData<Data>
        {
            public int steps, lateSteps, received;
            public ulong tick;
            public void Dispose() { }
        }
        public CombatPhaseProbe peer;
        public Data Snapshot => currentState;
        public Data Verified { get; private set; }
        protected override void Simulate(ref Data state, float delta)
        {
            state.steps++;
            state.tick = predictionManager.localTick;
        }
        protected override void LateSimulate(ref Data state, float delta)
        {
            state.lateSteps++;
            if (peer) peer.currentState.received++;
        }
        protected override void LateUpdateView(Data state, Data? verified)
        {
            if (verified.HasValue) Verified = verified.Value;
        }
    }
}
#endif
