using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using CapsuleGame;
using CapsuleGame.Combat;
using UnityEngine;

public static class ShieldChecks
{
    public static string Run()
    {
        if(UnityEditor.EditorApplication.isPlaying)throw new InvalidOperationException("Run in Edit Mode.");
        Directory.CreateDirectory("TestResults");File.Delete("TestResults/shield-checks.xml");
        var cases=new List<(string name,bool pass)>();
        void Check(string name,bool pass)=>cases.Add((name,pass));
        void Step(ref CombatState s,ulong tick,bool sample=true)=>AbilitySimulation.Begin(ref s,default,sample,tick,default,false,false,false,0);
        void Damage(ref CombatState s,int value,ulong tick)=>CombatEffects.Apply(ref s,value,0,0,default,tick);
        try
        {
            var s=CombatState.Initial(true);
            Check("player starts shield30 without cast or cost",s.hasShield&&s.shield==30&&s.health==100&&s.mana==100&&s.activations==0);
            var npc=CombatState.Initial();Check("training targets remain health only",!npc.hasShield&&npc.shield==0);
            Damage(ref s,12,100);Check("partial damage absorbed before health",s.shield==18&&s.health==100&&s.damageReceived==12);
            Step(ref s,400);Check("no recharge inside five second wait",s.shield==18);
            Step(ref s,409);Check("first point waits its recharge interval",s.shield==18);
            Step(ref s,410);Check("first point after delay plus one sixth second",s.shield==19);
            Step(ref s,410);Check("same tick cannot regenerate twice",s.shield==19);
            Step(ref s,460);Check("six points per second after wait",s.shield==24);
            Step(ref s,520);Check("partial shield fills exactly to cap",s.shield==30&&s.shieldRechargeAt==0);
            Step(ref s,10000);Check("full shield never overfills or expires",s.shield==30&&s.mana==100&&s.activations==0);
            s=CombatState.Initial(true);Damage(ref s,30,100);
            Check("depletion absorbs exact thirty",s.shield==0&&s.health==100);
            Step(ref s,400);Check("depleted shield remains zero through delay",s.shield==0);
            Step(ref s,460);Check("depleted shield regenerates six in first second",s.shield==6);
            Step(ref s,700);Check("full recharge takes five seconds after wait",s.shield==30);
            s=CombatState.Initial(true);Damage(ref s,40,100);
            Check("overflow reaches health after shield",s.shield==0&&s.health==90&&s.damageReceived==40);
            Damage(ref s,5,250);Step(ref s,559);
            Check("health damage while depleted restarts full wait",s.shield==0&&s.health==85&&s.shieldRechargeAt==560);
            Step(ref s,560);Check("recharge resumes after newest damage",s.shield==1);
            Damage(ref s,1,561);Step(ref s,870);
            Check("damage during recharge resets fractional progress",s.shield==0&&s.shieldRechargeAt==871);
            Step(ref s,871);Check("interrupted recharge restarts at one",s.shield==1);
            s=CombatState.Initial(true);Damage(ref s,30,100);
            CombatEffects.Apply(ref s,0,10,6,Vector3.right,399);Step(ref s,410);
            Check("status only zero damage does not delay recharge",s.shield==1);
            int health=s.health,shield=s.shield;ulong at=s.shieldRechargeAt;
            Damage(ref s,-10,411);Check("negative damage cannot heal or reset delay",s.health==health&&s.shield==shield&&s.shieldRechargeAt==at);
            s=CombatState.Initial(true);Damage(ref s,130,100);Step(ref s,1000);
            Check("dead players never regenerate shield",!s.Alive&&s.shield==0&&s.shieldRechargeAt==0);
            uint deaths=s.deaths;Damage(ref s,1,1001);Check("dead damage does not restart timer",s.deaths==deaths&&s.shieldRechargeAt==0);
            Check("respawn restores passive shield",AbilitySimulation.Respawn(ref s,1001)&&s.Alive&&s.hasShield&&s.shield==30&&s.shieldRechargeAt==0);
            Damage(ref npc,100,100);AbilitySimulation.Respawn(ref npc,220);Step(ref npc,1000);
            Check("target respawn never gains player shield",npc.Alive&&!npc.hasShield&&npc.shield==0);
            s=CombatState.Initial(true);Damage(ref s,30,100);Step(ref s,460,false);
            Check("missing owner input cannot stop passive recharge",s.shield==6);
            s=CombatState.Initial(true);Damage(ref s,30,100);var snapshot=s.Duplicate();
            Step(ref s,410);Damage(ref s,1,415);Step(ref s,825);var expected=s;
            s=snapshot;Step(ref s,410);Damage(ref s,1,415);Step(ref s,825);
            Check("rollback replay reproduces shield and schedule",s.shield==expected.shield&&s.shieldRechargeAt==expected.shieldRechargeAt&&s.damageReceived==expected.damageReceived);
            Check("snapshots own recharge state by value",snapshot.shield==0&&snapshot.shieldRechargeAt==410);
            s=CombatState.Initial(true);Damage(ref s,15,100);int mana=s.mana;at=s.shieldRechargeAt;
            var input=new CombatInput{count=1,a=new CombatCommand{ability=AbilityId.Shield,sequence=1,life=1,tick=101,trigger=TriggerKind.Press}};
            AbilitySimulation.Begin(ref s,input,true,101,default,false,false,false,0);
            Check("forged retired Shield press cannot refill or spend",s.shield==15&&s.mana==mana&&s.shieldRechargeAt==at&&s.activations==0&&s.lastFailure==CombatFailure.Malformed);
            input.a.trigger=TriggerKind.Equip;input.a.tick=102;AbilitySimulation.Begin(ref s,input,true,102,default,false,false,false,0);
            Check("retired Shield cannot be equipped",s.equipped==AbilityId.Bolt&&s.activations==0);
            Check("catalogue contains only six active attacks",CombatContract.Defaults().Length==6&&!CombatContract.Known(AbilityId.Shield));
        }
        catch(Exception e){cases.Add(("setup/runtime "+e,false));}
        File.WriteAllLines("TestResults/shield-checks.txt",cases.Select(c=>(c.pass?"PASS ":"FAIL ")+c.name));
        using(var xml=XmlWriter.Create("TestResults/shield-checks.xml",new XmlWriterSettings{Indent=true}))
        {
            xml.WriteStartElement("testsuite");xml.WriteAttributeString("name","PassiveShieldRegression");xml.WriteAttributeString("tests",cases.Count.ToString());xml.WriteAttributeString("failures",cases.Count(c=>!c.pass).ToString());
            foreach(var c in cases){xml.WriteStartElement("testcase");xml.WriteAttributeString("name",c.name);if(!c.pass)xml.WriteElementString("failure",c.name);xml.WriteEndElement();}xml.WriteEndElement();
        }
        if(cases.Any(c=>!c.pass))throw new InvalidOperationException(string.Join("\n",cases.Where(c=>!c.pass).Select(c=>c.name)));
        return cases.Count+" passive shield checks passed";
    }
}
