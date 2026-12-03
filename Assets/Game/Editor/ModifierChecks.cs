using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using CapsuleGame;
using CapsuleGame.Combat;
using UnityEngine;

public static class ModifierChecks
{
    public static string Run()
    {
        if(UnityEditor.EditorApplication.isPlaying)throw new InvalidOperationException("Run in Edit Mode.");
        Directory.CreateDirectory("TestResults");
        File.Delete("TestResults/modifier-checks.xml");
        var cases=new List<(string name,bool pass)>();
        void Check(string name,bool pass)=>cases.Add((name,pass));
        var position=new Vector3(-15,.04f,-12);
        CombatCommand Command(AbilityId ability,uint seq,ulong tick,TriggerKind trigger=TriggerKind.Press,ModifierId modifier=ModifierId.None)
            =>new CombatCommand{ability=ability,sequence=seq,life=1,tick=tick,trigger=trigger,modifier=modifier,point=position+Vector3.forward*3,validAim=true};
        CombatCommand Select(ModifierId modifier,uint seq,ulong tick)=>Command(AbilityId.None,seq,tick,TriggerKind.SetModifier,modifier);
        void Step(ref CombatState s,ulong tick,params CombatCommand[] commands)
        {
            var input=new CombatInput{count=(byte)commands.Length,channelHeld=true,chargeHeld=true,validAim=true,point=position+Vector3.forward*3};
            for(int i=0;i<commands.Length;i++)input.Set(i,commands[i]);
            AbilitySimulation.Begin(ref s,input,true,tick,position,false,false,false,(double)tick-3);
        }
        try
        {
            ControllerContractValidator.ValidateLab();
            CombatContractValidator.ValidateLab();
            Check("default modifier is None",CombatState.Initial().selectedModifier==ModifierId.None);
            for(int a=1;a<=6;a++)for(int m=0;m<CombatContract.ModifierCount;m++)
            {
                var ability=(AbilityId)a;
                var modifier=(ModifierId)m;
                var s=CombatState.Initial();
                s.equipped=ability;
                Step(ref s,100,Select(modifier,1,100),Command(ability,2,100));
                Check($"{ability}/{modifier} one accepted frozen cast",s.activations==1&&s.accepted.Get(ability)==1&&s.castModifier==modifier);
                var phase=s.phase;
                var cooldowns=s.cooldowns;
                int mana=s.mana;
                Step(ref s,101,Select(ModifierId.None,3,101));
                Check($"{ability}/{modifier} selection preserves committed cast and cost",s.selectedModifier==ModifierId.None&&s.castModifier==modifier&&s
                    .activations==1&&s.phase==phase&&s.mana==mana&&s.cooldowns.Get(ability)==cooldowns.Get(ability));
                if(ability==AbilityId.Charge)
                {
                    Step(ref s,160,Command(ability,4,160,TriggerKind.Release));
                    Check($"Charge/{modifier} release retains original modifier",s.pending&&s.castModifier==modifier&&s.pendingDamage==40&&s.activations==1);
                    Step(ref s,161,Command(ability,4,160,TriggerKind.Release));
                    Check($"Charge/{modifier} repeated release does not recreate impact",!s.pending&&s.activations==1&&s.accepted.charge==1);
                }
                var target=CombatState.Initial();
                ModifierEffects.Apply(ref target,modifier,new ActorKey{id=1,life=1},100);
                bool effect=modifier switch {
                    ModifierId.None=>target.slowUntil==0&&target.stunUntil==0&&target.silenceUntil==0&&target.dotNextTick==0,
                    ModifierId.Slow=>target.slowUntil==281&&AbilitySimulation.Movement(target,101).speedScale==.5f,
                    ModifierId.Stun=>target.stunUntil==161&&AbilitySimulation.Movement(target,101).blockActions,
                    ModifierId.Silence=>target.silenceUntil==221&&!AbilitySimulation.Movement(target,101).blockActions,
                    ModifierId.Bind=>target.bindUntil==221&&AbilitySimulation.Movement(target,101).blockActions&&target.stunUntil==0&&target.silenceUntil==0,
                    _=>target.dotUntil==280&&target.dotNextTick==160};
                Check($"{ability}/{modifier} target effect contract",effect&&target.health==100);
            }
            {
                var s=CombatState.Initial();
                Step(ref s,100,Command(AbilityId.Bolt,1,100),Select(ModifierId.Stun,2,100));
                Check("later selection does not rewrite earlier same-tick press",s.castModifier==ModifierId.None&&s.selectedModifier==ModifierId.Stun&&s
                    .activations==1);
                s=CombatState.Initial();
                Step(ref s,100,Select(ModifierId.Slow,1,100),Command(AbilityId.Bolt,2,100,TriggerKind.Press,ModifierId.Stun));
                Check("client cannot claim a different cast modifier",s.castModifier==ModifierId.Slow);
                Step(ref s,101,Select(ModifierId.Slow,1,100),Command(AbilityId.Bolt,2,100));
                Check("repeated selection and press have one payment",s.activations==1&&s.mana==95);
                Step(ref s,102,Select(ModifierId.Stun,3,102),Command(AbilityId.Bolt,4,102));
                Check("buffer freezes modifier at request",s.hasBuffered&&s.buffered.modifier==ModifierId.Stun);
                Step(ref s,103,Select(ModifierId.None,5,103));
                Step(ref s,106);
                Check("buffer cannot bypass original cooldown",s.activations==1&&!s.hasBuffered&&s.lastFailure==CombatFailure.Cooldown);
                s=CombatState.Initial();
                s.phase=CastPhase.Recovery;
                s.phaseUntil=102;
                Step(ref s,100,Select(ModifierId.Slow,1,100),Command(AbilityId.Bolt,2,100));
                Step(ref s,101,Select(ModifierId.Stun,3,101));
                Step(ref s,102);
                Check("buffered attack uses its frozen earlier selection",s.activations==1&&s.castModifier==ModifierId.Slow&&s.selectedModifier==ModifierId
                    .Stun);
                var snapshot=s;
                var copy=s.Duplicate();
                copy.selectedModifier=ModifierId.None;
                Check("modifier state snapshots are independent",snapshot.selectedModifier==ModifierId.Stun);
                CombatEffects.Apply(ref s,1000,0,0,default,103);
                AbilitySimulation.Respawn(ref s,223);
                Check("respawn preserves selection and clears received effects",s.selectedModifier==ModifierId.Stun&&s.dotNextTick==0&&s.silenceUntil==0);
            }
            {
                var bound=CombatState.Initial();
                ModifierEffects.Apply(ref bound,ModifierId.Bind,new ActorKey{id=1,life=1},100);
                Step(ref bound,101,Command(AbilityId.Bolt,1,101));
                Check("bind permits spells while blocking locomotion",bound.activations==1&&AbilitySimulation.Movement(bound,101).speedScale==0);
                Check("bind expires on its exact deadline",AbilitySimulation.Movement(bound,220).blockActions&&!AbilitySimulation.Movement(bound,221)
                    .blockActions);
                ModifierEffects.Apply(ref bound,ModifierId.Bind,default,150);
                Check("bind refresh extends one deadline",bound.bindUntil==271);
                CombatEffects.Apply(ref bound,1000,0,0,default,151);
                Check("death clears bind",bound.bindUntil==0);
            }
            foreach(var kind in new[]{"invalid","ability","lifetime","expired","future"})
            {
                var s=CombatState.Initial();
                var c=Select(ModifierId.Slow,1,100);
                if(kind=="invalid")c.modifier=(ModifierId)255;
                if(kind=="ability")c.ability=AbilityId.Bolt;
                if(kind=="lifetime")c.life=9;
                if(kind=="expired")c.tick=80;
                if(kind=="future")c.tick=101;
                Step(ref s,100,c);
                Check(kind+" selection rejected without resource/cast changes",s.selectedModifier==ModifierId.None&&s.activations==0&&s.mana==100&&s
                    .rejections==1);
            }
            for(int a=1;a<=6;a++)
            {
                var s=CombatState.Initial();
                s.equipped=(AbilityId)a;
                s.silenceUntil=200;
                Step(ref s,100,Command((AbilityId)a,1,100));
                Check("silence permission "+(AbilityId)a,a==1?s.activations==1:s.activations==0&&s.lastFailure==CombatFailure.Silenced&&s.consumed==1);
                Check("silence permits locomotion "+(AbilityId)a,!AbilitySimulation.Movement(s,100).blockActions);
                if(a!=1)
                {
                    Step(ref s,200);
                    Check("rejected silence input never fires on expiry "+(AbilityId)a,s.activations==0);
                    Step(ref s,201,Command((AbilityId)a,2,201));
                    Check("fresh post-silence cast "+(AbilityId)a,s.activations==1);
                }
            }
            foreach(var ability in new[]{AbilityId.GroundBox,AbilityId.Channel,AbilityId.Charge})
            {
                var s=CombatState.Initial();
                s.equipped=ability;
                Step(ref s,100,Command(ability,1,100));
                s.silenceUntil=300;
                Step(ref s,101);
                Check("silence intentionally interrupts "+ability,!s.pending&&s.phase!=CastPhase.Channel&&s.phase!=CastPhase.Charging&&s.phase!=CastPhase
                    .Windup);
            }
            {
                var s=CombatState.Initial();
                s.phase=CastPhase.Recovery;
                s.phaseUntil=102;
                s.stunUntil=102;
                Step(ref s,100,Command(AbilityId.Bolt,1,100));
                Check("stun rejects recovery input instead of buffering it",!s.hasBuffered&&s.lastFailure==CombatFailure.Stunned&&s.consumed==1);
                Step(ref s,102);
                Check("rejected stunned input never fires after expiry",s.activations==0&&s.mana==100);
                s=CombatState.Initial();
                s.phase=CastPhase.Recovery;
                s.phaseUntil=102;
                Step(ref s,100,Command(AbilityId.Bolt,1,100));
                s.stunUntil=102;
                Step(ref s,101);
                Step(ref s,102);
                Check("stun clears an earlier queued attack",!s.hasBuffered&&s.activations==0);
            }
            {
                var target=CombatState.Initial();
                var source=new ActorKey{id=1,life=1};
                ModifierEffects.Apply(ref target,ModifierId.Slow,source,100);
                ModifierEffects.Apply(ref target,ModifierId.Slow,source,150);
                Check("slow refreshes duration without magnitude stacking",target.slowUntil==331&&AbilitySimulation.Movement(target,151).speedScale==.5f);
                ModifierEffects.Apply(ref target,ModifierId.Stun,source,100);
                Check("separate status types coexist",target.slowUntil==331&&target.stunUntil==161);
                Check("stun exact end boundary",AbilitySimulation.Movement(target,160).blockActions&&!AbilitySimulation.Movement(target,161).blockActions);
                Check("slow exact end boundary",AbilitySimulation.Movement(target,330).speedScale==.5f&&AbilitySimulation.Movement(target,331).speedScale==1);
                ModifierEffects.Apply(ref target,ModifierId.None,source,151);
                Check("None is not a dispel",target.slowUntil==331);
                target=CombatState.Initial();
                ModifierEffects.Apply(ref target,ModifierId.DamageOverTime,source,100);
                Check("DoT has no immediate or early damage",ModifierEffects.TickDot(ref target,159,out _)==0&&target.health==100);
                Check("first DoT tick is2",ModifierEffects.TickDot(ref target,160,out _)==2&&target.health==98);
                Check("same DoT tick cannot repeat",ModifierEffects.TickDot(ref target,160,out _)==0&&target.health==98);
                ModifierEffects.TickDot(ref target,220,out _);
                ModifierEffects.TickDot(ref target,280,out _);
                Check("unrefreshed DoT exact three ticks total6",target.health==94&&target.damageReceived==6);
                ModifierEffects.TickDot(ref target,281,out _);
                Check("DoT expires without fourth tick",target.dotNextTick==0&&target.health==94);
                target=CombatState.Initial();
                ModifierEffects.Apply(ref target,ModifierId.DamageOverTime,source,100);
                for(ulong tick=101;tick<=159;tick++)ModifierEffects.Apply(ref target,ModifierId.DamageOverTime,source,tick);
                Check("rapid refresh never postpones first tick",target.dotNextTick==160&&ModifierEffects.TickDot(ref target,160,out _)==2);
                ModifierEffects.TickDot(ref target,220,out _);
                ModifierEffects.TickDot(ref target,280,out _);
                ModifierEffects.Apply(ref target,ModifierId.DamageOverTime,new ActorKey{id=2,life=1},290);
                Check("refresh after last due pulse preserves next deadline",target.dotNextTick==340&&target.dotUntil==470);
                Check("another source refreshes one schedule with explicit credit",ModifierEffects.TickDot(ref target,340,out var credited)==2&&credited.id==2&&
                    target.damageReceived==8);
                target=CombatState.Initial(true);
                ModifierEffects.Apply(ref target,ModifierId.DamageOverTime,source,100);
                ModifierEffects.TickDot(ref target,160,out _);
                Check("DoT uses shield absorption and recharge reset",target.shield==28&&target.health==100&&target.shieldRechargeAt==470);
                target=CombatState.Initial();
                target.health=1;
                ModifierEffects.Apply(ref target,ModifierId.DamageOverTime,source,100);
                ModifierEffects.TickDot(ref target,160,out _);
                Check("DoT death clears old-life schedule",!target.Alive&&target.dotNextTick==0&&target.dotUntil==0);
                AbilitySimulation.Respawn(ref target,280);
                ModifierEffects.TickDot(ref target,500,out _);
                Check("DoT never leaks across target respawn",target.health==100&&target.dotNextTick==0);
                target=CombatState.Initial();
                ModifierEffects.Apply(ref target,ModifierId.DamageOverTime,source,100);
                var before=target;
                ModifierEffects.TickDot(ref target,160,out _);
                ModifierEffects.Apply(ref target,ModifierId.DamageOverTime,source,170);
                ModifierEffects.TickDot(ref target,220,out _);
                var expected=JsonUtility.ToJson(target);
                target=before;
                ModifierEffects.TickDot(ref target,160,out _);
                ModifierEffects.Apply(ref target,ModifierId.DamageOverTime,source,170);
                ModifierEffects.TickDot(ref target,220,out _);
                Check("DoT rollback replay reproduces every state field",JsonUtility.ToJson(target)==expected);
            }
            {
                var world=default(CombatWorld.Data);
                Check("world processes tick0 once",world.BeginTick(0)&&!world.BeginTick(0));
                var entering=world;
                Check("world rejects repeated and older passes",world.BeginTick(10)&&!world.BeginTick(10)&&!world.BeginTick(9));
                world=entering;
                Check("restored world permits replay",world.BeginTick(10));
                var shot=new CombatProjectile.Data{initialized=true,modifier=ModifierId.Slow};
                var shotBefore=shot;
                Check("shot advances once per tick",shot.BeginTick(100)&&!shot.BeginTick(100)&&!shot.BeginTick(99));
                shot.initialized=false;
                Check("terminal shot cannot hit next tick",!shot.BeginTick(101));
                shot=shotBefore;
                Check("restored shot can replay with original modifier",shot.BeginTick(100)&&shot.modifier==ModifierId.Slow);
                var area=new CombatArea.Data{initialized=true,detonate=100,modifier=ModifierId.Stun};
                var areaBefore=area;
                Check("area detonates only once",!area.Detonate(99)&&area.Detonate(100)&&!area.Detonate(100)&&!area.Detonate(101));
                area=areaBefore;
                Check("restored area can replay with original modifier",area.Detonate(100)&&area.modifier==ModifierId.Stun);
                var set=new CombatHitSet();
                set.Begin();
                var hit=new CombatHit{sourceKey=new ActorKey{id=1,life=1},targetKey=new ActorKey{id=2,life=1},activation=1,ability=AbilityId.Channel};
                Check("duplicate same activation pulse and target suppressed",set.Add(hit)==CombatHitSet.Result.Added&&set.Add(hit)==CombatHitSet.Result
                    .Duplicate);
                hit.pulse=1;
                Check("legitimate next Channel pulse retained",set.Add(hit)==CombatHitSet.Result.Added);
                hit.activation++;
                Check("separate cast retained",set.Add(hit)==CombatHitSet.Result.Added);
                hit.sourceKey.life++;
                Check("different source lifetime retained",set.Add(hit)==CombatHitSet.Result.Added);
                hit.targetKey.life++;
                Check("different target lifetime retained",set.Add(hit)==CombatHitSet.Result.Added);
                set.Begin();
                Check("scratch keys do not leak into later passes",set.Add(hit)==CombatHitSet.Result.Added);
                set.Begin();
                bool collisions=true;
                for(uint i=0;i<64;i++)
                {
                    hit.activation=i*4096;
                    collisions&=set.Add(hit)==CombatHitSet.Result.Added;
                }
                hit.activation=32*4096;
                Check("colliding hashes retain distinct exact keys",collisions&&set.Add(hit)==CombatHitSet.Result.Duplicate);
                typeof(CombatHitSet).GetField("_generation",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(set,uint.MaxValue);
                set.Begin();
                Check("scratch generation wrap clears stale keys",set.Add(hit)==CombatHitSet.Result.Added);
                set.Begin();
                bool filled=true;
                for(uint i=0;i<4096;i++)
                {
                    hit.activation=i;
                    filled&=set.Add(hit)==CombatHitSet.Result.Added;
                }
                hit.activation=5000;
                Check("hash collisions resolve and capacity stays bounded",filled&&set.Add(hit)==CombatHitSet.Result.Full);
            }
            for(int seed=0;seed<64;seed++)
            {
                var rng=new System.Random(seed);
                var s=CombatState.Initial(true);
                uint sequence=0;
                bool valid=true,replayed=true;
                for(ulong tick=100;tick<700;tick++)
                {
                    var commands=new List<CombatCommand>();
                    if(rng.Next(4)==0)commands.Add(Select((ModifierId)rng.Next(5),++sequence,tick));
                    if(rng.Next(4)==0)commands.Add(Command((AbilityId)(1+rng.Next(6)),++sequence,tick,TriggerKind.Equip));
                    if(rng.Next(2)==0)commands.Add(Command(s.equipped,++sequence,tick));
                    if(rng.Next(7)==0)commands.Add(Command(AbilityId.Charge,++sequence,tick,TriggerKind.Release));
                    var before=s;
                    Step(ref s,tick,commands.ToArray());
                    string expected=JsonUtility.ToJson(s);
                    var replay=before;
                    Step(ref replay,tick,commands.ToArray());
                    replayed&=JsonUtility.ToJson(replay)==expected;
                    valid&=s.mana>=0&&s.mana<=100&&s.health==100&&s.shield==30&&CombatContract.KnownModifier(s.selectedModifier)&&s.activations==s.accepted
                        .strike+s.accepted.bolt+s.accepted.ray+s.accepted.ground+s.accepted.channel+s.accepted.charge;
                }
                Check("random combinations preserve resources/tallies seed"+seed,valid);
                Check("random entering-state replay identical seed"+seed,replayed);
            }
        }
        catch(Exception error)
        {
            cases.Add(("setup/runtime "+error,false));
        }
        RegressionReport.Write("modifier-checks","ModifierRegression",cases);
        RegressionReport.ThrowIfFailed(cases);
        return cases.Count+" modifier/combinations/replay checks passed";
    }
}
