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
    static void QueryAndShapeChecks(CombatChecksFixture checks)
    {
        var s=CombatState.Initial();
        var position=checks.Position;
        void Check(string name,bool pass,string detail="")=>checks.Check(name,pass,detail);
        CombatCommand Command(AbilityId id,uint seq=1,ulong tick=100,TriggerKind trigger=TriggerKind.Press)=>checks.Command(id,seq,tick,trigger);
        CombatInput Input(CombatCommand c)=>checks.Input(c);
        void Step(ref CombatState s,CombatInput input,ulong tick,bool sample=true,bool jump=false,bool dash=false)
            =>checks.Step(ref s,input,tick,sample,jump,dash);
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
    }

    static void FaultInjectionChecks(CombatChecksFixture checks)
    {
        var position=checks.Position;
        void Check(string name,bool pass,string detail="")=>checks.Check(name,pass,detail);
        CombatShape shape;
        int count;
        CombatFailure failure;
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
}
