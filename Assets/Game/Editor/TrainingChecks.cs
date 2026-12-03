using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using CapsuleGame;
using CapsuleGame.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class TrainingChecks
{
    public static string Run()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Run in Edit Mode.");
        Directory.CreateDirectory("TestResults");
        File.Delete("TestResults/training-checks.xml");
        var cases=new List<(string name,bool pass)>();
        void Check(string name,bool pass)=>cases.Add((name,pass));
        var authored=SceneManager.GetActiveScene();
        Scene fixture=default;
        try
        {
            ControllerContractValidator.ValidateLab();
            CombatContractValidator.ValidateLab();
            var position=new Vector3(-15,.04f,-12);
            CombatCommand Command(AbilityId id,uint sequence,ulong tick,TriggerKind trigger=TriggerKind.Press)=>new CombatCommand{ability=id,sequence=sequence,
                life=1,tick=tick,trigger=trigger,validAim=true,point=position+Vector3.forward*5};
            CombatInput Input(params CombatCommand[] commands)
            {
                var value=new CombatInput{count=(byte)commands.Length};
                for(int i=0;i<commands.Length;i++)value.Set(i,commands[i]);
                return value;
            }
            void Step(ref CombatState state,ulong tick,params CombatCommand[] commands)=>AbilitySimulation.Begin(ref state,Input(commands),true,tick,position,
                false,false,false,tick-3);
            var s=CombatState.Initial();
            Check("fresh join defaults to Bolt",s.equipped==AbilityId.Bolt);
            Step(ref s,100,Command(AbilityId.Ray,1,100));
            Check("unequipped attack rejected and consumed",s.activations==0&&s.consumed==1&&s.lastFailure==CombatFailure.NotEquipped);
            Step(ref s,101,Command(AbilityId.Ray,2,101,TriggerKind.Equip));
            Check("equip changes only selection",s.equipped==AbilityId.Ray&&s.activations==0&&s.mana==100&&s.phase==CastPhase.Ready);
            Step(ref s,102,Command(AbilityId.Shield,3,102,TriggerKind.Equip));
            Check("Shield cannot become primary",s.equipped==AbilityId.Ray&&s.lastFailure==CombatFailure.Malformed);
            Step(ref s,103,Command((AbilityId)255,4,103,TriggerKind.Equip));
            Check("unknown equipment rejected",s.equipped==AbilityId.Ray);
            s=CombatState.Initial();
            var stale=Command(AbilityId.Ray,1,100,TriggerKind.Equip);
            stale.life=9;
            Step(ref s,100,stale);
            Check("equip checks lifetime",s.equipped==AbilityId.Bolt&&s.lastFailure==CombatFailure.Lifetime);
            s=CombatState.Initial();
            Step(ref s,100,Command(AbilityId.Ray,1,80,TriggerKind.Equip));
            Check("expired equip rejected",s.equipped==AbilityId.Bolt&&s.lastFailure==CombatFailure.Expired);
            s=CombatState.Initial();
            Step(ref s,100,Command(AbilityId.Ray,1,101,TriggerKind.Equip));
            Check("future equip rejected",s.equipped==AbilityId.Bolt&&s.lastFailure==CombatFailure.Expired);
            s=CombatState.Initial();
            Step(ref s,100,Command(AbilityId.Ray,1,100,TriggerKind.Equip),Command(AbilityId.Ray,2,100));
            Check("ordered same-tick equip then fire",s.equipped==AbilityId.Ray&&s.activations==1&&s.mana==92);
            Step(ref s,101,Command(AbilityId.Ray,1,100,TriggerKind.Equip),Command(AbilityId.Ray,2,100));
            Check("repeated equip/fire costs once",s.activations==1&&s.mana==92&&s.rejections==0);
            s=CombatState.Initial();
            Step(ref s,100,Command(AbilityId.Bolt,1,100),Command(AbilityId.Ray,2,100,TriggerKind.Equip));
            Check("later switch invalidates unexecuted primary",s.equipped==AbilityId.Ray&&s.activations==0&&!s.pending);
            s=CombatState.Initial();
            Step(ref s,100,Command(AbilityId.Strike,1,100,TriggerKind.Equip),Command(AbilityId.Strike,2,100));
            ulong until=s.phaseUntil;
            Step(ref s,101,Command(AbilityId.Bolt,3,101,TriggerKind.Equip));
            Check("switch preserves committed melee windup",s.equipped==AbilityId.Bolt&&s.ability==AbilityId.Strike&&s.phase==CastPhase.Windup&&s
                .phaseUntil==until);
            Step(ref s,106);
            Check("original melee becomes active after switch",s.phase==CastPhase.Active&&s.ability==AbilityId.Strike);
            s=CombatState.Initial();
            Step(ref s,100,Command(AbilityId.Bolt,1,100));
            ulong cooldown=s.cooldowns.bolt;
            until=s.phaseUntil;
            Step(ref s,101,Command(AbilityId.Ray,2,101,TriggerKind.Equip));
            Check("equip preserves recovery and original cooldown",s.phase==CastPhase.Recovery&&s.phaseUntil==until&&s.cooldowns.bolt==cooldown&&s.mana==95);
            Step(ref s,102,Command(AbilityId.Ray,3,102));
            Check("selected recovery request can buffer",s.hasBuffered&&s.buffered.ability==AbilityId.Ray);
            Step(ref s,103,Command(AbilityId.Strike,4,103,TriggerKind.Equip));
            Check("switch invalidates old buffered request",!s.hasBuffered&&s.activations==1);
            Step(ref s,106,Command(AbilityId.Bolt,5,106,TriggerKind.Equip),Command(AbilityId.Bolt,6,106));
            Check("switch back cannot reset cooldown",s.activations==1&&s.cooldowns.bolt==cooldown&&s.lastFailure==CombatFailure.Cooldown);
            s=CombatState.Initial();
            s.equipped=AbilityId.Charge;
            var held=Input(Command(AbilityId.Charge,1,100));
            held.chargeHeld=true;
            AbilitySimulation.Begin(ref s,held,true,100,position,false,false,false,97);
            Step(ref s,150,Command(AbilityId.Bolt,2,150,TriggerKind.Equip),Command(AbilityId.Charge,3,150,TriggerKind.Release));
            Check("switch cancels charge without releasing or paying",s.phase==CastPhase.Ready&&!s.pending&&s.mana==100&&s.cooldowns.charge==0&&s
                .equipped==AbilityId.Bolt);
            s=CombatState.Initial();
            s.equipped=AbilityId.Channel;
            held=Input(Command(AbilityId.Channel,1,100));
            held.channelHeld=true;
            AbilitySimulation.Begin(ref s,held,true,100,position,false,false,false,97);
            held.count=0;
            AbilitySimulation.Begin(ref s,held,true,106,position,false,false,false,103);
            Step(ref s,107,Command(AbilityId.Ray,2,107,TriggerKind.Equip));
            Check("switch cancels channel with existing recovery",s.phase==CastPhase.Recovery&&!s.pending&&s.phaseUntil==113&&s.mana==99&&s.cooldowns
                .channel==130);
            s=CombatState.Initial(true);
            Step(ref s,100,Command(AbilityId.Shield,1,100));
            Check("retired Shield cannot be activated",s.shield==30&&s.equipped==AbilityId.Bolt&&s.mana==100&&s.activations==0);
            s.equipped=AbilityId.Charge;
            s.cooldowns.charge=400;
            CombatEffects.Apply(ref s,1000,0,0,Vector3.zero,101);
            AbilitySimulation.Respawn(ref s,221);
            Check("respawn preserves selected weapon and cooldown",s.life==2&&s.equipped==AbilityId.Charge&&s.cooldowns.charge==400&&s.consumed==0);
            s=CombatState.Initial();
            s.consumed=uint.MaxValue;
            Step(ref s,100,Command(AbilityId.Strike,0,100,TriggerKind.Equip));
            Check("equipment supports sequence wrap",s.equipped==AbilityId.Strike&&s.consumed==0);
            var original=CombatState.Initial();
            original.equipped=AbilityId.Ray;
            var copy=original.Duplicate();
            copy.equipped=AbilityId.Strike;
            Check("equipment state copy independent",original.equipped==AbilityId.Ray);
            var replay=CombatState.Initial();
            var initial=replay;
            Step(ref replay,100,Command(AbilityId.Ray,1,100,TriggerKind.Equip),Command(AbilityId.Ray,2,100));
            var expected=replay;
            replay=initial;
            Step(ref replay,100,Command(AbilityId.Ray,1,100,TriggerKind.Equip),Command(AbilityId.Ray,2,100));
            Check("equipment replay reproduces result",replay.equipped==expected.equipped&&replay.mana==expected.mana&&replay.activations==expected
                .activations&&replay.consumed==expected.consumed);

            var gate=new CombatGestureGate();
            gate.Sample(false,false,false,false);
            gate.Sample(true,true,false,false);
            Check("UI press does not attack",!gate.Press&&!gate.Held);
            gate.Sample(true,false,false,false);
            Check("dragging out remains captured",!gate.Press&&!gate.Held);
            gate.Sample(false,false,false,false);
            Check("UI release never releases charge",!gate.Release);
            gate.Sample(false,false,false,false);
            gate.Sample(true,false,false,false);
            Check("fresh world press admitted",gate.Press&&gate.Held);
            gate.Sample(true,false,false,false);
            Check("held world action is not repeated press",!gate.Press&&gate.Held);
            gate.Sample(false,false,false,false);
            Check("world release preserved",gate.Release&&!gate.Held);
            gate.Sample(false,false,false,false);
            gate.Sample(true,false,false,true);
            Check("fresh equip and press may share sample",gate.Press&&gate.Held);
            gate.Sample(true,false,false,true);
            Check("switch while held cancels gesture",!gate.Held&&!gate.Press);
            gate.Sample(false,false,false,false);
            Check("switch never releases old charge",!gate.Release);
            gate.Sample(false,false,false,false);
            gate.Sample(true,false,false,false);
            gate.Sample(false,false,true,false);
            Check("focus loss never creates release",!gate.Release&&!gate.Held);
            gate.Sample(true,false,false,false);
            Check("held input after focus needs neutral",!gate.Press&&!gate.Held);
            var cold=new CombatGestureGate();
            cold.Sample(true,false,false,false);
            Check("startup held button does not activate",!cold.Press&&!cold.Held);

            fixture=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            SceneManager.SetActiveScene(fixture);
            CombatActor Make(string path,Vector3 point)
            {
                var root=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                root.transform.position=point;
                var actor=root.GetComponent<CombatActor>();
                actor.RefreshReferences();
                actor.State=CombatState.Initial();
                actor.hurtbox.Bind();
                return actor;
            }
            var a=Make(ControllerContractValidator.PrefabPath,position);
            var b=Make(ControllerContractValidator.PrefabPath,position);
            var target=Make(CombatLabAuthoring.DummyPath,position+Vector3.forward*4);
            Check("training excludes player to player",!CombatContract.CanTarget(a,b));
            Check("training retains player to dummy",CombatContract.CanTarget(a,target));
            Check("dummy to player remains eligible",CombatContract.CanTarget(target,a));
            Physics.SyncTransforms();
            CombatQueries.BeginPass();
            int count=CombatQueries.Query(CombatShape.Ray(position+Vector3.up,position+Vector3.up+Vector3.forward*6,.15f),a,null,-1,out var failure);
            Check("overlapping player does not consume projectile contact",count>0&&failure==CombatFailure.None&&CombatQueries.Contact(0).actor==target);
            a.State=CombatState.Initial();
            b.State=CombatState.Initial();
            CombatQueries.BeginPass();
            count=CombatQueries.Query(CombatShape.Box(position+Vector3.up,Vector3.one*.5f,Quaternion.identity),a,null,-1,out failure);
            Check("area ignores overlapping other player",count==0&&failure==CombatFailure.None);
        }
        catch(Exception e)
        {
            cases.Add(("setup/runtime "+e,false));
        }
        finally
        {
            if(fixture.IsValid()&&fixture.isLoaded)EditorSceneManager.CloseScene(fixture,true);
            if(authored.IsValid()&&authored.isLoaded)SceneManager.SetActiveScene(authored);
            Physics.SyncTransforms();
        }
        RegressionReport.Write("training-checks","TrainingRegression",cases);
        RegressionReport.ThrowIfFailed(cases);
        return cases.Count+" training/equipment/gesture checks passed";
    }
}
