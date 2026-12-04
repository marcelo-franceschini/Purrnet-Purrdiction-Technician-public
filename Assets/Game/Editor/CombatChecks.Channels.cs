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
    static void ChannelChecks(CombatChecksFixture checks)
    {
        var s=CombatState.Initial();
        var position=checks.Position;
        void Check(string name,bool pass,string detail="")=>checks.Check(name,pass,detail);
        CombatCommand Command(AbilityId id,uint seq=1,ulong tick=100,TriggerKind trigger=TriggerKind.Press)=>checks.Command(id,seq,tick,trigger);
        CombatInput Input(CombatCommand c)=>checks.Input(c);
        void Step(ref CombatState s,CombatInput input,ulong tick,bool sample=true,bool jump=false,bool dash=false)
            =>checks.Step(ref s,input,tick,sample,jump,dash);
        s=CombatState.Initial();
        var channel=Input(Command(AbilityId.Channel));
        channel.channelHeld=true;
        Step(ref s,channel,100);
        for(ulong tick=101;tick<106;tick++)Step(ref s,new CombatInput {channelHeld=true},tick);
        Check("channel waits for first pulse",!s.pending&&s.mana==100);
        Step(ref s,new CombatInput {channelHeld=true},106);
        Check("channel pulse cost and cadence",s.pending&&s.mana==99&&s.nextPulse==112);
        Step(ref s,default,107);
        Check("real channel release stops",s.phase==CastPhase.Recovery&&!s.pending);
        s=CombatState.Initial();
        Step(ref s,channel,100);
        for(ulong tick=101;tick<=107;tick++)Step(ref s,default,tick,false);
        Check("lost held input stops channel",s.phase==CastPhase.Recovery&&!s.pending&&s.missing==7);
        s=CombatState.Initial();
        Step(ref s,channel,100);
        Step(ref s,new CombatInput{channelHeld=true},101,true,jump:true);
        Check("jump cancels channel",s.phase!=CastPhase.Channel);

        s=CombatState.Initial();
        var charge=Input(Command(AbilityId.Charge));
        charge.chargeHeld=true;
        Step(ref s,charge,100);
        Step(ref s,Input(Command(AbilityId.Charge,2,111,TriggerKind.Release)),111);
        Check("early charge release cancelled without cost",!s.pending&&s.phase==CastPhase.Ready&&s.mana==100);
        s=CombatState.Initial();
        Step(ref s,charge,100);
        Step(ref s,Input(Command(AbilityId.Charge,2,160,TriggerKind.Release)),160);
        Check("full charge authoritative duration and cost",s.pending&&s.pendingDamage==40&&s.mana==90&&s.cooldowns.charge==205);
        s=CombatState.Initial();
        Step(ref s,charge,100);
        for(ulong tick=101;tick<=107;tick++)Step(ref s,default,tick,false);
        Check("lost charge hold cannot invent release",s.phase==CastPhase.Ready&&!s.pending&&s.mana==100);
        s=CombatState.Initial();
        Step(ref s,charge,100);
        Step(ref s,new CombatInput{chargeHeld=true},220);
        Check("charge maximum hold cancels",s.phase==CastPhase.Ready&&!s.pending);
        s=CombatState.Initial();
        var tap=new CombatInput {count=2,a=Command(AbilityId.Charge),b=Command(AbilityId.Charge,2,100,TriggerKind.Release)};
        Step(ref s,tap,100);
        Check("same-tick charge tap cannot create a held charge",s.phase==CastPhase.Ready&&!s.pending&&s.mana==100);
        s=CombatState.Initial();
        Step(ref s,charge,100);
        var release=Command(AbilityId.Charge,2,160,TriggerKind.Release);
        release.point=position+Vector3.right*5;
        Step(ref s,Input(release),160);
        Check("charge release uses its frozen aim",s.pending&&s.direction==Vector3.right&&s.aim==release.point);
        Check("per-skill acceptance separates starts from delivery",s.accepted.charge==1&&s.accepted.bolt==0&&s.activations==1);
    }

    static void ChannelAndStatusChecks(CombatChecksFixture checks)
    {
        var s=CombatState.Initial();
        var position=checks.Position;
        void Check(string name,bool pass,string detail="")=>checks.Check(name,pass,detail);
        CombatCommand Command(AbilityId id,uint seq=1,ulong tick=100,TriggerKind trigger=TriggerKind.Press)=>checks.Command(id,seq,tick,trigger);
        CombatInput Input(CombatCommand c)=>checks.Input(c);
        void Step(ref CombatState s,CombatInput input,ulong tick,bool sample=true,bool jump=false,bool dash=false)
            =>checks.Step(ref s,input,tick,sample,jump,dash);
        var channel=Input(Command(AbilityId.Channel));
        s=CombatState.Initial();
        Step(ref s,channel,100);
        s.mana=0;
        s.regen=0;
        Step(ref s,new CombatInput {channelHeld=true},106);
        Check("channel cannot pulse without resource",!s.pending&&s.phase==CastPhase.Recovery&&s.pulses==0);
        s=CombatState.Initial();
        Step(ref s,channel,100);
        s.stunUntil=110;
        Step(ref s,new CombatInput {channelHeld=true},106);
        Check("stun interrupts before channel pulse",!s.pending&&s.phase!=CastPhase.Channel&&s.pulses==0);
        s=CombatState.Initial();
        s.health=50;
        s.shield=10;
        CombatEffects.Apply(ref s,0,30,0,Vector3.right*3,100);
        Check("status application does not heal health or shield",s.health==50&&s.shield==10&&s.external==Vector3.right*3);
        CombatEffects.Apply(ref s,100,0,0,default,101);
        uint deaths=s.deaths;
        CombatEffects.Apply(ref s,100,0,0,default,102);
        Check("dead target cannot be damaged twice",s.deaths==deaths&&s.health==0&&s.damageReceived==60);
        s=CombatState.Initial(true);
        Step(ref s,Input(Command(AbilityId.Shield)),100);
        CombatEffects.Apply(ref s,15,0,0,default,101);
        Step(ref s,Input(Command(AbilityId.Shield,2,102)),102);
        Check("retired shield request cannot refresh passive shield",s.shield==15&&s.activations==0&&s.mana==100);
        s=CombatState.Initial();
        s.accepted.bolt=3;
        s.cooldowns.bolt=999;
        CombatEffects.Apply(ref s,100,0,0,default,100);
        AbilitySimulation.Respawn(ref s,220);
        Check("respawn preserves per-skill evidence and cooldown",s.accepted.bolt==3&&s.cooldowns.bolt==999&&s.lifeStart==220);

        s=CombatState.Initial(true);
        Step(ref s,default,100);
        Check("passive shield starts full without mana cost",s.shield==30&&s.shieldRechargeAt==0&&s.mana==100);
        int applied=CombatEffects.Apply(ref s,40,30,6,new Vector3(20,3,0),101);
        Check("shield before health",applied==40&&s.shield==0&&s.health==90);
        Check("effect limits and next-tick timing",s.slowUntil==132&&s.stunUntil==108&&s.external==Vector3.right*6);
        Check("stun blocks next movement",AbilitySimulation.Movement(s,102).blockActions);
        Check("slow expires at declared boundary",AbilitySimulation.Movement(s,131).speedScale==.5f&&AbilitySimulation.Movement(s,132).speedScale==1);
        s=CombatState.Initial(true);
        Step(ref s,default,100);
        Step(ref s,default,280);
        Check("passive shield has no temporary expiration",s.shield==30);
        s=CombatState.Initial();
        s.cooldowns.bolt=900;
        s.consumed=44;
        CombatEffects.Apply(ref s,100,0,0,default,100);
        Check("death schedules bounded respawn",!s.Alive&&s.respawnAt==220&&s.deaths==1);
        Check("respawn not early",!AbilitySimulation.Respawn(ref s,219));
        Check("respawn new lifetime preserves exploit history",AbilitySimulation.Respawn(ref s,220)&&s.life==2&&s.health==100&&s.mana==100&&s.cooldowns
            .bolt==900&&s.consumed==44&&s.deaths==1);
    }
}
