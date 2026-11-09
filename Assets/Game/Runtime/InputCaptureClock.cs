using System;

namespace CapsuleGame
{
    // A local sampling decision only. It changes neither the simulation clock nor
    // server validation. Match TickManager's public boundary/interval semantics.
    public static class InputCaptureClock
    {
        static bool Valid(double now,double boundary,double interval)
            =>double.IsFinite(now)&&double.IsFinite(boundary)&&double.IsFinite(interval)&&interval>0;

        public static bool ExceedsCatchUpBudget(double now,double boundary,double interval,int maximumTicks)
            =>!Valid(now,boundary,interval)||maximumTicks<1||now>=boundary+interval*((double)maximumTicks+1);

        public static bool IsLiveSlot(double now,double boundary,double interval)
            =>Valid(now,boundary,interval)&&now<boundary+interval;
    }
}
