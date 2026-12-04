using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using CapsuleGame;
using CapsuleGame.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;


public static partial class CombatChecks
{
    static void AbilityAcceptanceChecks(CombatChecksFixture checks)
    {
        var position=checks.Position;
        void Check(string name,bool pass,string detail="")=>checks.Check(name,pass,detail);
        CombatCommand Command(AbilityId id,uint seq=1,ulong tick=100,TriggerKind trigger=TriggerKind.Press)=>checks.Command(id,seq,tick,trigger);
        CombatInput Input(CombatCommand c)=>checks.Input(c);
        void Step(ref CombatState s,CombatInput input,ulong tick,bool sample=true,bool jump=false,bool dash=false)
            =>checks.Step(ref s,input,tick,sample,jump,dash);
        var s=CombatState.Initial();
        Step(ref s,Input(Command(AbilityId.Bolt)),100);
        Check("bolt acceptance and one payment",s.pending&&s.activations==1&&s.mana==95&&s.cooldowns.bolt==118);
        Step(ref s,Input(Command(AbilityId.Bolt)),101);
        Check("recent delivery repeat inert",!s.pending&&s.activations==1&&s.mana==95&&s.rejections==0);
        Step(ref s,Input(Command(AbilityId.Strike,2,101)),101);
        Check("eligible recovery request buffered",s.hasBuffered&&s.buffered.ability==AbilityId.Strike);
        Step(ref s,default,106);
        Check("buffer accepted inside expiry",s.activations==2&&s.phase==CastPhase.Windup&&!s.hasBuffered);
        s=CombatState.Initial();
        Step(ref s,Input(Command(AbilityId.Bolt)),100);
        Step(ref s,Input(Command(AbilityId.Strike,2,101)),101);
        Step(ref s,default,110);
        Check("expired buffer cannot fire later",s.activations==1&&!s.hasBuffered);
        s=CombatState.Initial();
        var c=Command(AbilityId.Bolt);
        c.life=9;
        Step(ref s,Input(c),100);
        Check("old lifetime rejected and consumed",s.activations==0&&s.consumed==1&&s.lastFailure==CombatFailure.Lifetime);
        s=CombatState.Initial();
        c=Command(AbilityId.Bolt,tick:80);
        Step(ref s,Input(c),100);
        Check("expired command rejected",s.activations==0&&s.lastFailure==CombatFailure.Expired);
        s=CombatState.Initial();
        c=Command(AbilityId.Bolt,tick:101);
        Step(ref s,Input(c),100);
        Check("future command rejected",s.activations==0&&s.lastFailure==CombatFailure.Expired);
        s=CombatState.Initial();
        c=Command((AbilityId)255);
        Step(ref s,Input(c),100);
        Check("unknown skill rejected",s.activations==0&&s.lastFailure==CombatFailure.Malformed);
        s=CombatState.Initial();
        s.mana=0;
        Step(ref s,Input(Command(AbilityId.Bolt)),100);
        Check("resource eligibility enforced",s.activations==0&&s.mana==0&&s.lastFailure==CombatFailure.Resource);
        s=CombatState.Initial();
        c=Command(AbilityId.Bolt);
        c.point.x=float.NaN;
        Step(ref s,Input(c),100);
        Check("nonfinite aim rejected",s.activations==0&&s.lastFailure==CombatFailure.Aim);
        s=CombatState.Initial();
        s.consumed=uint.MaxValue;
        c=Command(AbilityId.Bolt,0);
        Step(ref s,Input(c),100);
        Check("real combat sequence wrap accepted",s.activations==1&&s.consumed==0);
        s=CombatState.Initial();
        s.consumed=uint.MaxValue;
        Step(ref s,default,100,false);
        Check("missing combat sample cannot wrap",s.activations==0&&s.consumed==uint.MaxValue);
        var sanitized=CombatInput.Sanitize(new CombatInput {count=255,channelHeld=true});
        Check("oversized command batch neutralized",sanitized.count==0&&!sanitized.channelHeld);
        var delivery=new CombatCommandDelivery();
        var frozen=Command(AbilityId.Bolt);
        Check("delivery accepts a frozen edge",delivery.Push(frozen));
        Vector3 frozenPoint=frozen.point;
        frozen.point=position+Vector3.right*8;
        var delivered=new CombatInput {channelHeld=true};
        delivery.CopyInto(ref delivered,1,101);
        Check("delivery preserves original sequence aim and tick",delivered.count==1&&delivered.a.sequence==1&&delivered.a.tick==100&&delivered.a
            .point==frozenPoint&&delivered.channelHeld);
        s=CombatState.Initial();
        Step(ref s,delivered,101);
        for(ulong retry=102;retry<=106;retry++)
        {
            delivery.CopyInto(ref delivered,1,retry);
            Step(ref s,delivered,retry);
        }
        Check("later input recovers a missed first tick without double payment",s.accepted.bolt==1&&s.activations==1&&s.mana==95&&s.cooldowns.bolt==119&&s
            .rejections==0);
        delivery.CopyInto(ref delivered,1,107);
        Check("delivery expires instead of refreshing its timestamp",delivered.count==0&&delivered.channelHeld);
        delivery.Push(Command(AbilityId.Bolt,2,110));
        delivery.CopyInto(ref delivered,2,110);
        Check("delivery cannot cross actor lifetime",delivered.count==0);
        delivery.Push(Command(AbilityId.Bolt,3,120));
        delivery.CopyInto(ref delivered,1,110);
        bool deferred=delivered.count==0;
        delivery.CopyInto(ref delivered,1,120);
        Check("delivery retains a command through a backwards tick correction",deferred&&delivered.count==1&&delivered.a.sequence==3&&delivered.a
            .tick==120);
        delivery.Reset();
        bool bounded=true;
        for(uint i=1;i<=4;i++)bounded&=delivery.Push(Command(AbilityId.Bolt,i,130));
        Check("delivery queue enforces four edges",bounded&&!delivery.Push(Command(AbilityId.Bolt,5,130)));
    }

    static void DenialRewindAndVictimChecks(CombatChecksFixture checks)
    {
        var s=CombatState.Initial();
        var position=checks.Position;
        void Check(string name,bool pass,string detail="")=>checks.Check(name,pass,detail);
        CombatCommand Command(AbilityId id,uint seq=1,ulong tick=100,TriggerKind trigger=TriggerKind.Press)=>checks.Command(id,seq,tick,trigger);
        CombatInput Input(CombatCommand c)=>checks.Input(c);
        void Step(ref CombatState s,CombatInput input,ulong tick,bool sample=true,bool jump=false,bool dash=false)
            =>checks.Step(ref s,input,tick,sample,jump,dash);
        s=CombatState.Initial();
        s.mana=0;
        var denied=Input(Command(AbilityId.Bolt));
        Step(ref s,denied,100);
        s.mana=100;
        Step(ref s,denied,101);
        Check("repeating a rejected request cannot become a free new cast",s.activations==0&&s.mana==100&&s.rejections==1&&s.consumed==1);
        Check("delayed ray cannot extend total server rewind",System.Math.Abs(AbilitySimulation.ClampHistory(80,100)-91)<.0001);
        Check("future history cannot move query beyond server tick",AbilitySimulation.ClampHistory(105,100)==100);
        Check("nonfinite historical request remains invalid",double.IsNaN(AbilitySimulation.ClampHistory(double.NaN,100)));
        s=CombatState.Initial();
        Step(ref s,Input(Command(AbilityId.Ray,tick:96)),100);
        Check("ray uses original frozen command time inside total cap",s.pending&&System.Math.Abs(s.lagTick-93)<.0001);

        s=CombatState.Initial();
        Step(ref s,Input(Command(AbilityId.Strike)),100);
        for(ulong tick=101;tick<106;tick++)Step(ref s,default,tick);
        Check("melee windup boundary",s.phase==CastPhase.Windup);
        Step(ref s,default,106);
        Check("melee active boundary",s.phase==CastPhase.Active&&s.phaseUntil==112);
        Step(ref s,default,112);
        Check("melee recovery boundary",s.phase==CastPhase.Recovery&&s.phaseUntil==124);
        Step(ref s,default,124);
        Check("melee ready boundary",s.phase==CastPhase.Ready);
        var victims=default(VictimSet);
        for(uint id=1;id<=16;id++)Check("bounded unique victim "+id,victims.Add(new ActorKey{id=id,life=1}));
        Check("victim repeat rejected",!victims.Add(new ActorKey{id=1,life=1}));
        Check("victim capacity enforced",!victims.Add(new ActorKey{id=99,life=1}));
        var copied=victims;
        copied=default;
        Check("value ledger copy independent",victims.count==16&&copied.count==0);

    }
}
