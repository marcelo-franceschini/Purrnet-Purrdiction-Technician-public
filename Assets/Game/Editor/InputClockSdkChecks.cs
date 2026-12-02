using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using PurrNet.Prediction;

public static class InputClockSdkChecks
{
    public static string Run()
    {
        var cases=new List<(string name,bool pass)>();
        var method=typeof(PredictionManager).GetMethod("SkippedInputClockAdvance",BindingFlags.Static|BindingFlags.NonPublic)
            ??throw new InvalidOperationException("Reviewed skipped-input-clock patch required");
        foreach(uint normal in new uint[]{0,1,5,8})foreach(uint skipped in new uint[]{0,1,3,55,95,1000})foreach(ulong pauses in new ulong[]{0,1,5,10000})
        {
            uint elapsed=normal+skipped;
            ulong actual=(ulong)method.Invoke(null,new object[]{elapsed,normal,pauses,94UL});
            ulong expected=skipped>pauses?Math.Min(skipped-pauses,94UL):0;
            cases.Add(($"clock advance elapsed{elapsed} normal{normal} pauses{pauses}",actual==expected));
        }
        ulong invalid=(ulong)method.Invoke(null,new object[]{1U,5U,0UL,94UL});
        cases.Add(("excess callback count cannot underflow",invalid==0));
        invalid=(ulong)method.Invoke(null,new object[]{uint.MaxValue,0U,0UL,94UL});
        cases.Add(("extreme frame is capped to history capacity",invalid==94));
        invalid=(ulong)method.Invoke(null,new object[]{20U,5U,0UL,0UL});
        cases.Add(("zero recovery capacity cannot advance",invalid==0));
        uint wrapped=unchecked(2U-uint.MaxValue);
        invalid=(ulong)method.Invoke(null,new object[]{wrapped,1U,0UL,94UL});
        cases.Add(("native uint tick wrap remains bounded",wrapped==3&&invalid==2));
        RegressionReport.Write("input-clock-sdk-checks","InputClockSdkRegression",cases);
        RegressionReport.ThrowIfFailed(cases,"SDK input-clock regression failed");
        return cases.Count+" SDK input-clock checks passed";
    }
}
