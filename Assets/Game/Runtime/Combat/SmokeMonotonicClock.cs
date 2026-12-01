#if CAPSULE_SMOKE_TESTS
using System;
using System.Runtime.InteropServices;

namespace CapsuleGame.Combat
{
    // Windows qualification peers share the OS QPC epoch. Mono's Stopwatch can
    // instead use a process-relative epoch despite advertising the same rate.
    // Linux peers (side task, December 1, 2026) use CLOCK_MONOTONIC, which is also
    // system-wide, counted in nanoseconds.
    // Diagnostics only: never used to schedule or authorize simulation actions.
    public static class SmokeMonotonicClock
    {
        [DllImport("kernel32.dll")] static extern bool QueryPerformanceCounter(out long value);
        [DllImport("kernel32.dll")] static extern bool QueryPerformanceFrequency(out long value);
        [StructLayout(LayoutKind.Sequential)] struct TimeSpec { public long seconds, nanoseconds; }
        [DllImport("libc", EntryPoint = "clock_gettime")] static extern int ClockGetTime(int clock, out TimeSpec value);
        const int ClockMonotonic = 1;
        static readonly bool Linux = RuntimeInformation.IsOSPlatform(OSPlatform.Linux);
        public static readonly long Frequency = ReadFrequency();
        static long ReadFrequency()
        {
            if (Linux) return 1_000_000_000L;
            if (!QueryPerformanceFrequency(out long value) || value <= 0)
                throw new InvalidOperationException("Qualification requires Windows QPC");
            return value;
        }
        public static long Timestamp()
        {
            if (Linux)
            {
                if (ClockGetTime(ClockMonotonic, out var spec) != 0)
                    throw new InvalidOperationException("Qualification CLOCK_MONOTONIC read failed");
                return spec.seconds * 1_000_000_000L + spec.nanoseconds;
            }
            if (!QueryPerformanceCounter(out long value))
                throw new InvalidOperationException("Qualification QPC read failed");
            return value;
        }
    }
}
#endif
