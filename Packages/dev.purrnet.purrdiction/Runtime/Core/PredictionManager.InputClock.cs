using System;

namespace PurrNet.Prediction
{
    public partial class PredictionManager
    {
        uint _inputClockFrameTick,_inputClockNormalTicks,_inputClockSimulatedTicks;
        ulong _inputClockFrameHead;
        bool _inputClockTracking;
        public ulong inputClockSkippedTicksTotal {get;private set;}
        public ulong inputClockRecoveredTicksTotal {get;private set;}

        internal static ulong SkippedInputClockAdvance(uint elapsed,uint normal,ulong pauses,ulong maximum)
        {
            ulong skipped=elapsed>normal?elapsed-normal:0;
            ulong paused=Math.Min(skipped,pauses);
            return Math.Min(skipped-paused,maximum);
        }
        void ResetInputClock()
        {
            _inputClockFrameTick=_inputClockNormalTicks=_inputClockSimulatedTicks=0;_inputClockFrameHead=0;_inputClockTracking=false;
            inputClockSkippedTicksTotal=inputClockRecoveredTicksTotal=0;
        }
        void RecoverSkippedInputClock()
        {
            if(_tickManager==null||!isSpawned||!isClient||cachedIsServer)return;
            uint clock=_tickManager.localTick;
            if(_inputClockTracking)
            {
                uint elapsed=unchecked(clock-_inputClockFrameTick);
                ulong skipped=elapsed>_inputClockNormalTicks?elapsed-_inputClockNormalTicks:0;
                ulong allowed=SkippedInputClockAdvance(elapsed,_inputClockNormalTicks,_pauseAdvanceTicks,verifiedHistoryWindowTicks-2);
                ulong expected=_inputClockFrameHead+_inputClockSimulatedTicks+allowed;
                // A full checkpoint or disabled-manager reconciliation may already
                // have recovered some/all of this gap. Never apply it twice.
                ulong advance=expected>localTick?Math.Min(expected-localTick,allowed):0;
                _pauseAdvanceTicks-=Math.Min(_pauseAdvanceTicks,skipped);
                inputClockSkippedTicksTotal+=skipped;
                if(advance>0)
                {
                    // Advance only this client's prediction head for normal ticks
                    // the network clock skipped. No input, physics, event or
                    // authoritative server tick is synthesized for those slots.
                    localTick+=advance;localTickInContext=localTick;
                    _leadAdjustGateTick=localTick;
                    inputClockRecoveredTicksTotal+=advance;
                    ResetSlackController();
                }
            }
        }
        void RememberInputClockFrame()
        {
            if(_tickManager==null)return;
            _inputClockTracking=true;_inputClockFrameTick=_tickManager.localTick;
            _inputClockFrameHead=localTick;_inputClockNormalTicks=_inputClockSimulatedTicks=0;
        }
    }
}
