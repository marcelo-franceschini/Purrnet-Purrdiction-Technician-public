using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using CapsuleGame;
using CapsuleGame.Combat;
using PurrNet;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class AuthorityChecks
{
    public static string Run()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode required");
        var cases=new List<(string name,bool pass)>();
        void Check(string name,bool pass)=>cases.Add((name,pass));
        var authored=SceneManager.GetActiveScene();
        Scene fixture=default;
        Mesh mesh=null;
        try
        {
            ControllerContractValidator.ValidateLab();
            CombatContractValidator.ValidateLab();
            Check("30 admitted players plus authored targets fit bounded actor storage",ControllerContract.MaxPlayers==30&&CombatContract.MaxActors>=36&&
                CombatContract.MaxActors<=96);
            Check("per-source projectile/area limits fit30-player world capacity",CombatContract.MaxBolts>=30*CombatContract.MaxBoltsPerActor&&CombatContract
                .MaxAreas>=30*CombatContract.MaxAreasPerActor);
            var network=UnityEngine.Object.FindAnyObjectByType<NetworkManager>();
            var rules=UnityEngine.Object.Instantiate(network.networkRules);
            try
            {
                Check("strict network rules accepted",ControllerContractValidator.AuthorityRuleErrors(rules,network).Length==0);
                foreach(string field in new[]{"_defaultRpcRules.ignoreRequireServerAttribute","_defaultRpcRules.ignoreRequireOwnerAttribute",
                    "_defaultRpcRules.targetRpcsCanTargetServer","_hostMigrationRules.sharePlayerCookiesWithPeers"})
                {
                    var serialized=new SerializedObject(rules);
                    serialized.FindProperty(field).boolValue=true;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    Check("unsafe rule rejected "+field,ControllerContractValidator.AuthorityRuleErrors(rules,network).Length>0);
                    serialized.FindProperty(field).boolValue=false;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                var data=new SerializedObject(rules);
                data.FindProperty("_defaultSpawnRules.spawnAuth").intValue=(int)ConnectionAuth.Everyone;
                data.ApplyModifiedPropertiesWithoutUndo();
                Check("client network-spawn permission rejected",ControllerContractValidator.AuthorityRuleErrors(rules,network).Length>0);
                Check("missing authority rules rejected",ControllerContractValidator.AuthorityRuleErrors(null,network).Length>0);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rules);
            }
            var values=new[]{0f,1f,-1f,float.MaxValue,float.MinValue,float.Epsilon,float.NaN,float.PositiveInfinity,float.NegativeInfinity};
            foreach(var x in values)foreach(var y in values)
            {
                var input=CapsuleMotor.Validate(new CapsuleMotor.MoveInput{hasSample=true,move=new Vector2(x,y)});
                Check("movement finite bounded "+x+"/"+y,float.IsFinite(input.move.x)&&float.IsFinite(input.move.y)&&input.move.sqrMagnitude<=1.00001f);
            }
            for(int count=0;count<=255;count++)
            {
                var input=CombatInput.Sanitize(new CombatInput{count=(byte)count,channelHeld=true,chargeHeld=true});
                Check("batch boundary "+count,count<=4?input.count==count:input.count==0&&!input.channelHeld&&!input.chargeHeld);
            }
            var point=new Vector3(-4.5f,.04f,-12);
            CombatCommand Command(uint sequence=1)=>new CombatCommand{sequence=sequence,life=1,tick=100,ability=AbilityId.Bolt,trigger=TriggerKind.Press,
                validAim=true,point=point+Vector3.back*5};
            {
                CombatState Near()
                {
                    var value=CombatState.Initial(true);
                    value.cooldowns.bolt=106;
                    return value;
                }
                void Step(ref CombatState value,ulong tick,CombatInput input=default,bool activeDash=false)
                    =>AbilitySimulation.Begin(ref value,input,true,tick,point,false,false,activeDash,tick);
                var press=new CombatInput{count=1,a=Command()};
                var s=Near();
                var entering=s;
                Step(ref s,100,press);
                Check("near cooldown waits without payment or timestamp refresh",s.hasBuffered&&s.buffered.tick==100&&s.consumed==1&&s.activations==0&&s
                    .mana==100);
                Step(ref s,105);
                Check("near cooldown cannot execute one tick early",s.hasBuffered&&s.activations==0&&s.mana==100);
                Step(ref s,106);
                var committed=s;
                Check("near cooldown commits exactly at server deadline",!s.hasBuffered&&s.activations==1&&s.mana==95&&s.cooldowns.bolt==124);
                Step(ref s,106,press);
                Check("buffered delivery repeat cannot pay or activate twice",s.activations==1&&s.mana==95&&!s.hasBuffered);
                s=Near();
                s.cooldowns.bolt=107;
                Step(ref s,100,press);
                Check("cooldown beyond six tick window still rejected",!s.hasBuffered&&s.activations==0&&s.lastFailure==CombatFailure.Cooldown);
                s=Near();
                Step(ref s,100,press);
                Step(ref s,107);
                Check("near cooldown does not extend original expiry",!s.hasBuffered&&s.activations==0&&s.mana==100);
                s=Near();
                s.selectedModifier=ModifierId.Slow;
                Step(ref s,100,press);
                var change=Command(2);
                change.tick=102;
                change.ability=AbilityId.None;
                change.trigger=TriggerKind.SetModifier;
                change.modifier=ModifierId.Stun;
                Step(ref s,102,new CombatInput{count=1,a=change});
                Step(ref s,106);
                Check("near cooldown preserves frozen modifier across later selection",s.activations==1&&s.castModifier==ModifierId.Slow&&s
                    .selectedModifier==ModifierId.Stun);
                s=Near();
                Step(ref s,100,press);
                change=Command(2);
                change.tick=102;
                change.ability=AbilityId.Ray;
                change.trigger=TriggerKind.Equip;
                Step(ref s,102,new CombatInput{count=1,a=change});
                Step(ref s,106);
                Check("weapon switch cancels near cooldown intent",s.activations==0&&!s.hasBuffered&&s.equipped==AbilityId.Ray);
                s=Near();
                Step(ref s,100,press);
                s.stunUntil=110;
                Step(ref s,101);
                Step(ref s,110);
                Check("stun clears near cooldown intent permanently",s.activations==0&&!s.hasBuffered);
                s=Near();
                Step(ref s,100,press);
                s.silenceUntil=110;
                Step(ref s,101);
                Step(ref s,110);
                Check("silence clears near cooldown spell intent",s.activations==0&&!s.hasBuffered);
                s=Near();
                Step(ref s,100,press);
                s.mana=0;
                Step(ref s,106);
                Check("near cooldown rechecks actual resources at commit",s.activations==0&&s.mana==0&&!s.hasBuffered&&s.lastFailure==CombatFailure.Resource);
                s=Near();
                Step(ref s,100,press);
                change=Command(2);
                change.tick=104;
                change.point+=Vector3.right;
                Step(ref s,104,new CombatInput{count=1,a=change});
                Step(ref s,106);
                Check("newest near cooldown request supersedes older intent",s.activations==1&&s.consumed==2&&s.aim==change.point&&!s.hasBuffered);
                s=Near();
                Step(ref s,100,press);
                s.life=2;
                Step(ref s,106);
                Check("near cooldown intent cannot cross lifetime",s.activations==0&&!s.hasBuffered);
                s=Near();
                Step(ref s,100,press,true);
                Check("active dash cannot queue near cooldown attack",s.activations==0&&!s.hasBuffered&&s.lastFailure==CombatFailure.Busy);
                s=entering;
                Step(ref s,100,press);
                Step(ref s,106);
                Check("near cooldown rollback replay reproduces complete state",JsonUtility.ToJson(s)==JsonUtility.ToJson(committed));
                s=Near();
                var batch=new CombatInput{count=4};
                for(uint i=0;i<4;i++)
                {
                    var c=Command(i+1);
                    c.point+=Vector3.right*i;
                    batch.Set((int)i,c);
                }
                Step(ref s,100,batch);
                Step(ref s,106);
                Check("four near cooldown presses produce only newest single cast",s.activations==1&&s.consumed==4&&s.aim==batch.d.point&&s.mana==95);
            }
            for(int trigger=4;trigger<=255;trigger++)
            {
                var s=CombatState.Initial(true);
                var c=Command();
                c.trigger=(TriggerKind)trigger;
                AbilitySimulation.Begin(ref s,new CombatInput{count=1,a=c},true,100,point,false,false,false,100);
                Check("invalid trigger cannot activate "+trigger,s.activations==0&&s.mana==100&&s.shield==30&&s.lastFailure==CombatFailure.Malformed);
            }
            for(int modifier=6;modifier<=255;modifier++)
            {
                var s=CombatState.Initial(true);
                var c=Command();
                c.trigger=TriggerKind.SetModifier;
                c.ability=AbilityId.None;
                c.modifier=(ModifierId)modifier;
                AbilitySimulation.Begin(ref s,new CombatInput{count=1,a=c},true,100,point,false,false,false,100);
                Check("invalid modifier cannot alter selection "+modifier,s.selectedModifier==ModifierId.None&&s.activations==0&&s.mana==100);
            }
            foreach(uint advance in new[]{0u,1u,1024u,1025u,uint.MaxValue})
            {
                uint consumed=100;
                bool accepted=CapsuleSimulation.ConsumeAction(unchecked(100+advance),ref consumed);
                Check("bounded movement sequence "+advance,accepted==(advance>0&&advance<=1024));
                uint prior=consumed;
                Check("repeated movement edge inert "+advance,!CapsuleSimulation.ConsumeAction(consumed,ref consumed)&&consumed==prior);
            }
            foreach(var vector in new[]{new Vector3(float.NaN,0,0),new Vector3(0,float.PositiveInfinity,0),new Vector3(0,0,float.NegativeInfinity),
                Vector3.one*4097})
            {
                var c=Command();
                c.point=vector;
                var input=new CapsuleMotor.MoveInput{hasSample=true,combat=new CombatInput{count=1,a=c}};
                // Runtime-generated packers initialize in Play/player startup;
                // wire serialization is exercised by the hostile built client.
                var received=CapsuleMotor.Validate(input);
                var s=CombatState.Initial(true);
                AbilitySimulation.Begin(ref s,received.combat,true,100,point,false,false,false,100);
                Check("nonfinite/out-of-range aim rejected "+vector,s.activations==0&&s.mana==100&&s.lastFailure==CombatFailure.Aim);
            }
            for(int seed=0;seed<32;seed++)
            {
                var random=new System.Random(seed);
                var s=CombatState.Initial(true);
                bool valid=true;
                uint sequence=0;
                for(ulong tick=100;tick<1100;tick++)
                {
                    var c=Command(++sequence);
                    c.tick=random.Next(4)==0?tick+1:random.Next(4)==0?tick-20:tick;
                    c.life=random.Next(10)==0?uint.MaxValue:s.life;
                    c.ability=(AbilityId)random.Next(256);
                    c.trigger=(TriggerKind)random.Next(256);
                    c.modifier=(ModifierId)random.Next(256);
                    var before=s;
                    var input=new CombatInput{count=(byte)random.Next(256),a=c,b=c,c=c,d=c};
                    input=CombatInput.Sanitize(input);
                    AbilitySimulation.Begin(ref s,input,true,tick,point,false,false,false,tick);
                    var replay=before;
                    AbilitySimulation.Begin(ref replay,input,true,tick,point,false,false,false,tick);
                    valid&=s.mana>=0&&s.mana<=100&&s.health==100&&s.shield==30&&CombatContract.KnownModifier(s.selectedModifier)&&s.activations-before
                        .activations<=1&&JsonUtility.ToJson(s)==JsonUtility.ToJson(replay);
                }
                Check("1000 hostile/random batches remain bounded and replay exactly seed"+seed,valid);
            }
            fixture=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            SceneManager.SetActiveScene(fixture);
            var root=new GameObject("Concave world regression");
            root.transform.position=new Vector3(500,0,500);
            mesh=new Mesh{vertices=new[]{new Vector3(-2,0,0),new Vector3(-2,3,0),new Vector3(2,3,0),new Vector3(2,0,0)},triangles=new[]{0,1,2,0,2,3}};
            mesh.RecalculateBounds();
            root.AddComponent<MeshCollider>().sharedMesh=mesh;
            int warnings=0;
            Application.LogCallback observe=(message,trace,type)=>
            {
                if(message.Contains("Physics.ClosestPoint"))warnings++;
            };
            Application.logMessageReceived+=observe;
            try
            {
                Physics.SyncTransforms();
                CombatQueries.BeginPass();
                int contacts=CombatQueries.Query(CombatShape.Box(new Vector3(500,1,500),Vector3.one,
                    Quaternion.identity),null,null,-1,out var failure);
                Check("concave mesh overlap retains world candidate without unsupported closest-point warning",contacts==1&&CombatQueries.Contact(0).world&&
                    warnings==0&&failure==CombatFailure.None);
                }
            finally
            {
                Application.logMessageReceived-=observe;
            }
            var target=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(CombatLabAuthoring.DummyPath));
            target.transform.position=new Vector3(500,.04f,502);
            var actor=target.GetComponent<CombatActor>();
            actor.RefreshReferences();
            actor.hurtbox.Bind();
            actor.State=CombatState.Initial();
            Physics.SyncTransforms();
            CombatQueries.BeginPass();
            Check("concave mesh still blocks actual damage visibility",!CombatQueries.Visible(new Vector3(500,1,498),actor,out var blocked)&&
                blocked==CombatFailure.None);
        }
        catch(Exception error)
        {
            cases.Add(("setup/runtime "+error,false));
        }
        finally
        {
            if(fixture.IsValid())
            {
                EditorSceneManager.CloseScene(fixture,true);
                SceneManager.SetActiveScene(authored);
            }
            if(mesh)UnityEngine.Object.DestroyImmediate(mesh);
            CombatContract.ResetDefaults();
        }
        Directory.CreateDirectory("TestResults");
        RegressionReport.Write("authority-checks","AuthorityRegression",cases);
        RegressionReport.ThrowIfFailed(cases);
        return cases.Count+" authority/boundary/concave checks passed";
    }
}
