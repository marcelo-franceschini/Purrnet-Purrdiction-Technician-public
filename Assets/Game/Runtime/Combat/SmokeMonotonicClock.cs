#if CAPSULE_SMOKE_TESTS
using System;
using System.Runtime.InteropServices;

namespace CapsuleGame.Combat
{
    // Windows qualification peers share the OS QPC epoch. Mono's Stopwatch can
    // instead use a process-relative epoch despite advertising the same rate.
    // Diagnostics only: never used to schedule or authorize simulation actions.
    public static class SmokeMonotonicClock
    {
        [DllImport("kernel32.dll")] static extern bool QueryPerformanceCounter(out long value);
        [DllImport("kernel32.dll")] static extern bool QueryPerformanceFrequency(out long value);
        public static readonly long Frequency = ReadFrequency();
        static long ReadFrequency()
        {
            if (!QueryPerformanceFrequency(out long value) || value <= 0)
                throw new InvalidOperationException("Qualification requires Windows QPC");
            return value;
        }
        public static long Timestamp()
        {
            if (!QueryPerformanceCounter(out long value))
                throw new InvalidOperationException("Qualification QPC read failed");
            return value;
        }
    }
}
#endif
