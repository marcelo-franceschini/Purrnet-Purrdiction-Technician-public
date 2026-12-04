#if CAPSULE_SMOKE_TESTS || CAPSULE_COMBAT_DIAGNOSTICS
using System;
using System.Collections.Generic;
using PurrNet.Packing;

namespace PurrNet.Prediction
{
    // Diagnostic/smoke observers only. No wire fields, scheduling decisions or simulation
    // state depend on these callbacks. The application must copy before decoding.
    public static class InputPipelineDiagnostics
    {
        public delegate void Observer(PredictionManager manager, byte stage, byte decision,
            ulong owner, ulong tick, ulong firstTick, uint tickCount,
            PredictedComponentID component, BitPacker bits, int origin, int length);

        public static event Observer observed;
        public static ulong callbackFailures { get; private set; }
        public static bool enabled => observed != null;

        public static void Reset()
        {
            observed = null;
            callbackFailures = 0;
        }

        internal static void Emit(PredictionManager manager, byte stage, byte decision,
            PlayerID owner, ulong tick, ulong firstTick, uint tickCount,
            PredictedComponentID component = default, BitPacker bits = null, int origin = 0, int length = 0)
        {
            if (observed == null)
                return;
            try
            {
                observed(manager, stage, decision, owner.id.value, tick, firstTick, tickCount, component, bits, origin, length);
            }
            catch
            {
                callbackFailures++;
            }
        }
    }

    public partial class PredictionManager
    {
        void ObserveInputSpans(byte stage, byte decision, PlayerID owner, ulong tick,
            ulong firstTick, uint tickCount, BitPacker bits, List<InputHistorySpan> spans)
        {
            if (!InputPipelineDiagnostics.enabled || spans == null)
                return;
            foreach (var span in spans)
                InputPipelineDiagnostics.Emit(this, stage, decision, owner, tick, firstTick,
                    tickCount, span.id, bits, span.bitOrigin, span.bitLength);
        }

        void ObservePrunedInput(InputQueue queue, ulong tick, InputQueueValue entry)
        {
            if (!InputPipelineDiagnostics.enabled)
                return;
            foreach (var pair in _clientTicks)
            {
                if (!ReferenceEquals(pair.Value, queue))
                    continue;
                ObserveInputSpans(7, 4, pair.Key, tick, tick, 1, entry.inputPacket, entry.spans);
                return;
            }
        }
    }
}
#endif
