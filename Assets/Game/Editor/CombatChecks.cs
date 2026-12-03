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

public static class CombatChecks
{
    public static string Run()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Run combat regression in Edit Mode.");
        Directory.CreateDirectory("TestResults");
        File.Delete("TestResults/combat-checks.xml");
        File.Delete("TestResults/combat-checks.txt");
        var results=new List<(string name,bool pass,string detail)>();
        void Check(string name,bool pass,string detail="")
        {
            results.Add((name,pass,detail));
        }
        var authored=SceneManager.GetActiveScene();
        Scene fixture=default;
        try
        {
            CombatContractValidator.ValidateLab();
            fixture=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            SceneManager.SetActiveScene(fixture);
            var position=new Vector3(-15,.04f,-12);
            CombatCommand Command(AbilityId id,uint seq=1,ulong tick=100,TriggerKind trigger=TriggerKind.Press)=>new CombatCommand {ability=id,sequence=seq,
                life=1,tick=tick,trigger=trigger,point=position+Vector3.forward*5,validAim=true};
            CombatInput Input(CombatCommand c)=>new CombatInput {count=1,a=c};
            void Step(ref CombatState s,CombatInput input,ulong tick,bool sample=true,bool jump=false,bool dash=false)
            {
                // These fixtures isolate existing skill mechanics with the requested skill
                // already equipped. EquipmentChecks tests actual equip/permission transitions.
                if(input.count>0&&CombatContract.Primary(input.a.ability))s.equipped=input.a.ability;
                AbilitySimulation.Begin(ref s,input,sample,tick,position,jump,dash,false,Math.Max(0,(double)tick-3));
            }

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
            s=CombatState.Initial();
            var snapshot=s.Duplicate();
            Step(ref s,Input(Command(AbilityId.Bolt)),100);
            var expected=s;
            s=snapshot;
            Step(ref s,Input(Command(AbilityId.Bolt)),100);
            Check("ability snapshot replay",s.activations==expected.activations&&s.mana==expected.mana&&s.phaseUntil==expected.phaseUntil&&s.cooldowns
                .bolt==expected.cooldowns.bolt);

            var shape=CombatShape.Box(position+Vector3.up,Vector3.one,Quaternion.Euler(0,45,0));
            Check("shape descriptor keeps exact dimensions",shape.extents==Vector3.one&&shape.origin==position+Vector3.up&&shape.Valid);
            shape.origin.x=float.NaN;
            Check("malformed query shape rejected",!shape.Valid);
            shape=CombatShape.Box(position+Vector3.up,Vector3.one,Quaternion.identity);
            shape.kind=(ShapeKind)255;
            Check("unknown primitive kind cannot silently become a sphere",!shape.Valid);
            Check("ground placement valid",AbilitySimulation.ValidPlacement(position,position+Vector3.right-Vector3.up*.04f,12));
            Check("ground placement range enforced",!AbilitySimulation.ValidPlacement(position,position+Vector3.right*13,12));

            var blocker=new GameObject("Combat query blocker");
            blocker.transform.position=position+Vector3.up+Vector3.forward*3;
            var wall=blocker.AddComponent<BoxCollider>();
            wall.size=new Vector3(3,3,.1f);
            Physics.SyncTransforms();
            CombatQueries.BeginPass();
            shape=CombatShape.Ray(position+Vector3.up,position+Vector3.up+Vector3.forward*8,.15f);
            int count=CombatQueries.Query(shape,null,null,-1,out var failure);
            Check("sphere sweep stops at thin static wall",count>0&&CombatQueries.Contact(0).world&&CombatQueries.Contact(0).distance<3&&failure==CombatFailure
                .None);
            var ray=CombatShape.Ray(position+Vector3.up,position+Vector3.up+Vector3.forward*8);
            count=CombatQueries.Query(ray,null,null,-1,out failure);
            Check("finite ray sees static blocker",count>0&&CombatQueries.Contact(0).world);
            count=CombatQueries.Query(ray,null,null,100,out failure);
            Check("historical query never silently uses live fallback",count==0&&failure==CombatFailure.HistoryUnavailable);
            count=CombatQueries.Query(CombatShape.Ray(position+Vector3.up,position+Vector3.up+Vector3.forward*8,.15f),null,null,100,out failure);
            Check("unsupported historical sphere cannot use live overlap",count==0&&failure==CombatFailure.Malformed);
            count=CombatQueries.Query(ray,null,null,double.NaN,out failure);
            Check("nonfinite history cannot select live query mode",count==0&&failure==CombatFailure.Malformed);
            UnityEngine.Object.DestroyImmediate(blocker);
            var sourceFixture=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ControllerContractValidator.PrefabPath));
            var targetFixture=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(CombatLabAuthoring.DummyPath));
            GameObject occluder=null;
            try
            {
                var source=sourceFixture.GetComponent<CombatActor>();
                var victim=targetFixture.GetComponent<CombatActor>();
                source.RefreshReferences();
                victim.RefreshReferences();
                source.hurtbox.Bind();
                victim.hurtbox.Bind();
                source.State=CombatState.Initial();
                victim.State=CombatState.Initial();
                sourceFixture.transform.position=position;
                targetFixture.transform.position=position+Vector3.forward*.6f;
                Physics.SyncTransforms();
                CombatQueries.BeginPass();
                shape=CombatShape.Box(position+Vector3.up,Vector3.one,Quaternion.identity);
                count=CombatQueries.Query(shape,source,null,-1,out failure);
                Check("melee start overlap filters its source and finds the target",count==1&&CombatQueries.Contact(0).actor==victim&&failure==CombatFailure
                    .None);
                targetFixture.transform.position=position+Vector3.forward*3;
                Physics.SyncTransforms();
                CombatQueries.BeginPass();
                shape=CombatShape.Box(position+Vector3.up,Vector3.one*.5f,Quaternion.identity);
                shape.swept=true;
                shape.end+=Vector3.forward*4;
                count=CombatQueries.Query(shape,source,null,-1,out failure);
                Check("translated melee box detects the swept target",count==1&&CombatQueries.Contact(0).actor==victim&&CombatQueries.Contact(0).distance>1);
                occluder=new GameObject("Combat visibility blocker");
                occluder.transform.position=position+Vector3.up+Vector3.forward*1.5f;
                var cover=occluder.AddComponent<BoxCollider>();
                cover.size=new Vector3(3,3,.1f);
                Physics.SyncTransforms();
                CombatQueries.BeginPass();
                shape=CombatShape.Ray(position+Vector3.up,position+Vector3.up+Vector3.forward*4,.15f);
                count=CombatQueries.Query(shape,source,null,-1,out failure);
                Check("solid cover sorts before a target behind it",count>=2&&CombatQueries.Contact(0).world&&CombatQueries.Contact(1).actor==victim);
                Check("per-victim visibility cannot reach through cover",!CombatQueries.Visible(position+Vector3.up,victim,out failure)&&failure==CombatFailure
                    .None);
                UnityEngine.Object.DestroyImmediate(occluder);
                occluder=null;
                victim.State.health=0;
                Physics.SyncTransforms();
                CombatQueries.BeginPass();
                count=CombatQueries.Query(shape,source,null,-1,out failure);
                Check("dead hurtbox is neither damageable nor a projectile blocker",count==0&&failure==CombatFailure.None);
                victim.State=CombatState.Initial();
                targetFixture.transform.position=position+Vector3.up*4;
                Physics.SyncTransforms();
                CombatQueries.BeginPass();
                shape=CombatShape.Box(position+Vector3.up,new Vector3(2,1,2),Quaternion.identity);
                count=CombatQueries.Query(shape,source,null,-1,out failure);
                Check("area has finite height and misses an elevated target",count==0&&failure==CombatFailure.None);
                occluder=new GameObject("Forced motion wall");
                occluder.transform.position=position+Vector3.right*.8f+Vector3.up;
                cover=occluder.AddComponent<BoxCollider>();
                cover.size=new Vector3(.1f,4,3);
                Physics.SyncTransforms();
                var capsule=sourceFixture.GetComponent<CharacterController>();
                var motion=new CapsuleMotor.MoveState {spawn=position,facing=Vector3.forward,combat=CombatState.Initial()};
                var constraint=new MovementConstraint {enabled=true,speedScale=0,external=Vector3.right*6};
                for(int i=0;i<90;i++)CapsuleSimulation.Step(capsule,new CapsuleMotor.MoveInput {hasSample=true},ref motion,1f/60,ControllerContract.WorldMask,
                    constraint);
                Check("combat forced motion uses capsule wall collision",sourceFixture.transform.position.x-position.x<.5f&&motion.grounded);
                capsule.enabled=false;
                sourceFixture.transform.position=position+Vector3.up*3;
                capsule.enabled=true;
                motion=new CapsuleMotor.MoveState {spawn=position,facing=Vector3.forward,combat=CombatState.Initial()};
                motion.combat.stunUntil=1000;
                for(int i=0;i<120;i++)CapsuleSimulation.Step(capsule,new CapsuleMotor.MoveInput {hasSample=true,jumpSequence=1,dashSequence=1},ref motion,1f/60,
                    ControllerContract.WorldMask,AbilitySimulation.Movement(motion.combat,(ulong)(100+i)));
                Check("stun preserves gravity and landing while blocking jump and dash",motion.grounded&&motion.jumpActivations==0&&motion.dashActivations==0&&
                    sourceFixture.transform.position.y<.1f);
            }
            finally
            {
                if(occluder)UnityEngine.Object.DestroyImmediate(occluder);
                UnityEngine.Object.DestroyImmediate(sourceFixture);
                UnityEngine.Object.DestroyImmediate(targetFixture);
            }
            CombatQueries.BeginPass();
            for(int i=0;i<CombatContract.QueryBudget;i++)CombatQueries.Query(ray,null,null,-1,out _);
            count=CombatQueries.Query(ray,null,null,-1,out failure);
            Check("per-pass work budget fails closed",count==0&&failure==CombatFailure.QueryLimit&&CombatQueries.Work==CombatContract.QueryBudget+1);
            // Fault injection must be detected by the validator, without changing the authored prefab.
            var actorPrefab=AssetDatabase.LoadAssetAtPath<GameObject>(ControllerContractValidator.PrefabPath);
            var actorFixture=UnityEngine.Object.Instantiate(actorPrefab);
            try
            {
                var actorHistory=new SerializedObject(actorFixture.GetComponent<PurrNet.ColliderRollback>());
                actorHistory.FindProperty("_autoAddAllChildren").boolValue=true;
                actorHistory.ApplyModifiedPropertiesWithoutUndo();
                bool rejected=false;
                try
                {
                    CombatContractValidator.ValidateActor(actorFixture);
                }
                catch(InvalidOperationException)
                {
                    rejected=true;
                }
                Check("history auto-add configuration fault rejected",rejected);
                actorHistory.FindProperty("_autoAddAllChildren").boolValue=false;
                actorHistory.ApplyModifiedPropertiesWithoutUndo();
                actorFixture.transform.localScale=Vector3.one*2;
                rejected=false;
                try
                {
                    CombatContractValidator.ValidateActor(actorFixture);
                }
                catch(InvalidOperationException)
                {
                    rejected=true;
                }
                Check("scaled collision actor fault rejected",rejected);
                actorFixture.transform.localScale=Vector3.one;
                actorFixture.AddComponent<BoxCollider>().enabled=false;
                rejected=false;
                try
                {
                    CombatContractValidator.ValidateActor(actorFixture);
                }
                catch(InvalidOperationException)
                {
                    rejected=true;
                }
                Check("extra actor collider fault rejected even when disabled",rejected);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(actorFixture);
            }
            for(int i=0;i<257;i++)
            {
                var g=new GameObject("Overflow collider "+i);
                g.layer=CombatContract.HurtLayer;
                g.transform.position=position+Vector3.up+Vector3.right*(i*.0001f);
                g.AddComponent<SphereCollider>().radius=.01f;
            }
            Physics.SyncTransforms();
            CombatQueries.BeginPass();
            shape=CombatShape.Box(position+Vector3.up,Vector3.one,Quaternion.identity);
            count=CombatQueries.Query(shape,null,null,-1,out failure);
            Check("candidate saturation stops without arbitrary prefix",count==0&&failure==CombatFailure.QueryLimit&&CombatQueries.Overflows>0);

            var catalogue=AssetDatabase.LoadAssetAtPath<AbilityCatalogue>(CombatLabAuthoring.CataloguePath);
            var copy=UnityEngine.Object.Instantiate(catalogue);
            try
            {
                copy.definitions[0].halfExtents.x=-1;
                bool rejected=false;
                try
                {
                    copy.Validate();
                }
                catch(InvalidOperationException)
                {
                    rejected=true;
                }
                Check("catalogue invalid geometry detected",rejected);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(copy);
            }
        }
        catch(Exception e)
        {
            Check("setup/runtime",false,e.ToString());
        }
        finally
        {
            if(fixture.IsValid())EditorSceneManager.CloseScene(fixture,true);
            if(authored.IsValid())SceneManager.SetActiveScene(authored);
        }
        int failures=0;
        var lines=new List<string>();
        foreach(var result in results)
        {
            if(!result.pass)failures++;
            lines.Add((result.pass?"PASS ":"FAIL ")+result.name+": "+result.detail);
        }
        string summary=$"{results.Count-failures}/{results.Count} combat checks passed";
        File.WriteAllText("TestResults/combat-checks.txt",summary+"\n"+string.Join("\n",lines));
        using(var xml=XmlWriter.Create("TestResults/combat-checks.xml",new XmlWriterSettings{Indent=true}))
        {
            xml.WriteStartElement("testsuite");
            xml.WriteAttributeString("name","CombatRegression");
            xml.WriteAttributeString("tests",results.Count.ToString());
            xml.WriteAttributeString("failures",failures.ToString());
            xml.WriteStartElement("properties");
            foreach(var property in new[]{("release",ControllerContract.Release),("configuration",ControllerContract.Fingerprint),("utc",DateTime.UtcNow
                .ToString("O"))})
            {
                xml.WriteStartElement("property");
                xml.WriteAttributeString("name",property.Item1);
                xml.WriteAttributeString("value",property.Item2);
                xml.WriteEndElement();
            }
            xml.WriteEndElement();
            foreach(var result in results)
            {
                xml.WriteStartElement("testcase");
                xml.WriteAttributeString("name",result.name);
                if(!result.pass)xml.WriteElementString("failure",result.detail);
                xml.WriteEndElement();
            }
            xml.WriteEndElement();
        }
        if(failures>0)throw new InvalidOperationException(summary+"\n"+string.Join("\n",lines.FindAll(s=>s.StartsWith("FAIL"))));
        return summary;
    }
    public static void RunBatch()
    {
        EditorSceneManager.OpenScene(ControllerSceneBuilder.ScenePath);
        Debug.Log(Run());
    }
}
