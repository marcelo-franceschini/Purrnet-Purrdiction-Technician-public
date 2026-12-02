using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using CapsuleGame;
using CapsuleGame.Combat;
using PurrNet;
using PurrNet.Modules;
using UnityEngine;

public static class InputTimingChecks
{
    public static string Run()
    {
        var cases=new List<(string name,bool pass)>();
        void Check(string name,bool pass)=>cases.Add((name,pass));
        var network=UnityEngine.Object.FindAnyObjectByType<NetworkManager>();
        if(!network)throw new InvalidOperationException("Lab network required");
        var boundary=typeof(TickManager).GetField("_lastTickTime",BindingFlags.Instance|BindingFlags.NonPublic);
        foreach(int maximum in new[]{1,3,5,8})foreach(int owed in new[]{1,2,3,4,5,6,8,12,24})
        {
            var ticks=new TickManager(ControllerContract.TickRate,network,null,false,maximum);
            double now=Time.unscaledTimeAsDouble,interval=ticks.tickDeltaDouble*ticks.tickPacingScale;
            boundary.SetValue(ticks,now-owed*interval-.001);
            bool deferred=InputCaptureClock.ExceedsCatchUpBudget(now,ticks.lastTickTime,interval,maximum);
            int normal=0,reliable=0,live=0;
            ticks.onTick+=()=>{normal++;if(InputCaptureClock.IsLiveSlot(now,ticks.lastTickTime,interval))live++;};
            ticks.onReliableTick+=()=>reliable++;
            ticks.Update();
            Check($"native normal-tick budget owed{owed} max{maximum}",normal==Math.Min(owed,maximum)&&reliable==owed);
            Check($"live-slot capture opportunity owed{owed} max{maximum}",live==(owed<=maximum?1:0));
            Check($"defer exactly when native skips simulation owed{owed} max{maximum}",deferred==(owed>maximum));
            Check($"clock ready after native frame completion owed{owed} max{maximum}",InputCaptureClock.IsLiveSlot(now,ticks.lastTickTime,interval));
        }
        foreach(double interval in new[]{1d/60,1d/60*.98,1d/60*1.02})
        {
            const double start=123;
            Check("slot before deadline "+interval,InputCaptureClock.IsLiveSlot(start+interval*.9,start,interval));
            Check("slot on next boundary deferred "+interval,!InputCaptureClock.IsLiveSlot(start+interval,start,interval));
            Check("exact budget boundary "+interval,!InputCaptureClock.ExceedsCatchUpBudget(start+5*interval,start,interval,5));
            Check("first skipped-tick boundary "+interval,InputCaptureClock.ExceedsCatchUpBudget(start+6*interval,start,interval,5));
        }
        foreach(double invalid in new[]{double.NaN,double.PositiveInfinity,double.NegativeInfinity,0,-1})
            Check("invalid interval fails closed "+invalid,!InputCaptureClock.IsLiveSlot(10,9,invalid)&&InputCaptureClock.ExceedsCatchUpBudget(10,9,invalid,5));
        foreach(int recoveredTick in new[]{107,112,125,200})
        {
            var delivery=new CombatCommandDelivery();var old=new CombatCommand{sequence=1,life=1,tick=100,ability=AbilityId.Bolt,trigger=TriggerKind.Press,validAim=true,point=Vector3.back*5};
            delivery.Push(old);CombatInput input=default;delivery.CopyInto(ref input,1,104);
            Check("capture identity not renewed before recovery "+recoveredTick,input.count==1&&input.a.tick==100&&input.a.sequence==1);
            delivery.CopyInto(ref input,1,(ulong)recoveredTick);
            Check("old command expires through head recovery "+recoveredTick,input.count==0);
            old.sequence=2;old.tick=(ulong)recoveredTick;delivery.Push(old);delivery.CopyInto(ref input,1,(ulong)recoveredTick);
            var state=CombatState.Initial(true);AbilitySimulation.Begin(ref state,input,true,(ulong)recoveredTick,default,false,false,false,0);
            uint accepted=state.activations;AbilitySimulation.Begin(ref state,input,true,(ulong)recoveredTick+1,default,false,false,false,0);
            Check("fresh post-recovery Press executes once "+recoveredTick,accepted==1&&state.activations==1&&state.consumed==2);
        }
        {
            var delivery=new CombatCommandDelivery();
            var original=new CombatCommand {sequence=7,life=1,tick=100,ability=AbilityId.Bolt,
                trigger=TriggerKind.Press,validAim=true,point=Vector3.forward*5};
            delivery.Push(original);CombatInput input=default;
            delivery.CopyInto(ref input,1,97);
            Check("rollback never uploads a future captured command",input.count==0);
            var newer=original;newer.sequence=8;newer.tick=98;delivery.Push(newer);
            delivery.CopyInto(ref input,1,98);
            Check("newer command cannot overtake retained future sequence",input.count==0);
            delivery.Prune(1,98);delivery.CopyInto(ref input,1,100);
            Check("rollback retains original command and sequence order",input.count==2&&input.a.sequence==7&&input.b.sequence==8&&input.a.tick==100&&input.a.point==original.point);
            delivery.CopyInto(ref input,1,106);
            Check("retained command keeps inclusive six-tick expiry",input.count==1&&input.a.tick==100);
            delivery.CopyInto(ref input,1,107);
            Check("rollback retention never renews command lifetime",input.count==0);
            delivery.Push(original);delivery.CopyInto(ref input,2,98);
            delivery.CopyInto(ref input,1,100);
            Check("life transition discards future commands too",input.count==0);
        }
        Directory.CreateDirectory("TestResults");
        File.WriteAllLines("TestResults/input-timing-checks.txt",cases.Select(c=>(c.pass?"PASS ":"FAIL ")+c.name));
        using(var xml=XmlWriter.Create("TestResults/input-timing-checks.xml",new XmlWriterSettings{Indent=true}))
        {
            xml.WriteStartElement("testsuite");xml.WriteAttributeString("name","InputTimingRegression");xml.WriteAttributeString("tests",cases.Count.ToString());xml.WriteAttributeString("failures",cases.Count(c=>!c.pass).ToString());
            foreach(var c in cases){xml.WriteStartElement("testcase");xml.WriteAttributeString("name",c.name);if(!c.pass)xml.WriteElementString("failure",c.name);xml.WriteEndElement();}xml.WriteEndElement();
        }
        if(cases.Any(c=>!c.pass))throw new InvalidOperationException(string.Join("\n",cases.Where(c=>!c.pass).Select(c=>c.name)));
        return cases.Count+" input timing checks passed";
    }
}
