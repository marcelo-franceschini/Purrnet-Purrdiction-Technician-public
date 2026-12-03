using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using CapsuleGame;
using CapsuleGame.Combat;
using PurrNet.Prediction;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class AbilityNextChecks
{
    public static string Run()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Run in Edit Mode.");
        var cases=new List<(string name,bool pass)>();
        void Check(string name,bool pass)=>cases.Add((name,pass));
        var originalScene=SceneManager.GetActiveScene();
        var original=UnityEngine.Object.FindAnyObjectByType<CombatWorld>().catalogue;
        var profile=ScriptableObject.CreateInstance<AbilityCatalogue>();
        profile.definitions=CombatContract.Defaults();
        profile.includeExamples=true;
        var motion=ScriptableObject.CreateInstance<AbilityMotionProfile>();
        var registered=new List<CombatActor>();
        Scene fixture=default;
        try
        {
            CombatContract.Install(profile);
            Vector3 p=new Vector3(-15,.04f,-12);
            CombatState Equipped(AbilityDefinitionId key)
            {
                var s=CombatState.Initial();
                s.equipped=AbilityDefinitions.Get(key).spec.id;
                s.equippedDefinition=key;
                return s;
            }
            CombatInput Input(AbilityDefinitionId key,uint seq,ulong tick,TriggerKind trigger=TriggerKind.Press,bool held=false,Vector3? aim=null)
                =>new CombatInput {count=1,channelHeld=held,chargeHeld=held,validAim=true,point=aim??p+Vector3.forward*5,
                    a=new CombatCommand {ability=AbilityDefinitions.Get(key).spec.id,definition=key,sequence=seq,life=1,tick=tick,trigger=trigger,validAim=true,
                        point=aim??p+Vector3.forward*5}};
            void Step(ref CombatState s,ulong tick,CombatInput input=default)=>AbilitySimulation.Begin(ref s,input,true,tick,p,false,false,false,97);
            var s=Equipped(AbilityDefinitionId.ChargedRay);
            Step(ref s,100,Input(AbilityDefinitionId.ChargedRay,1,100,held:true));
            Step(ref s,112,Input(AbilityDefinitionId.ChargedRay,2,112,TriggerKind.Release));
            Check("minimum charged ray retains ten damage through final preparation",s.phase==CastPhase.Windup&&s.pendingDamage==10&&!s.pending&&s.mana==85&&s
                .cooldowns.ray==202);
            Step(ref s,117);
            Check("charged ray cannot fire before final windup",!s.pending);
            Step(ref s,118);
            Check("charged ray releases once with release power",s.pending&&s.pendingDamage==10&&s.phase==CastPhase.Recovery);
            Step(ref s,119,Input(AbilityDefinitionId.ChargedRay,2,112,TriggerKind.Release));
            Check("repeated charged ray release inert",!s.pending&&s.activations==1);
            s=Equipped(AbilityDefinitionId.SustainedBlizzard);
            Step(ref s,100,Input(AbilityDefinitionId.SustainedBlizzard,1,100,held:true));
            Check("sustained field starts in placement windup",s.phase==CastPhase.Windup&&!s.pending);
            Step(ref s,112,new CombatInput{channelHeld=true});
            Check("sustain creates one area and commits inclusive final tick",s.pending&&s.phase==CastPhase.Channel&&s.phaseUntil==322);
            var area=CombatArea.Data.Create(new ActorKey{id=1,life=1},s.activations,ModifierId.Stun,AbilityDefinitionId.SustainedBlizzard,112);
            var pulseTicks=new List<ulong>();
            bool noParallelRay=true;
            for(ulong tick=113;tick<=322;tick++)
            {
                Step(ref s,tick,new CombatInput{channelHeld=true});
                noParallelRay&=!s.pending;
                if(area.Advance(tick))pulseTicks.Add(tick);
            }
            Check("sustain owns six exact pulses beyond old hold limit",pulseTicks.SequenceEqual(new ulong[]{172,202,232,262,292,322})&&s.phase==CastPhase
                .Channel&&!area.initialized);
            Check("sustain emits no parallel ray or duplicate mana charge",noParallelRay&&s.pulses==0&&s.mana==100);
            Step(ref s,323,new CombatInput{channelHeld=true});
            Check("sustain ends only after final pulse tick",s.phase==CastPhase.Recovery);
            s=Equipped(AbilityDefinitionId.SustainedBlizzard);
            Step(ref s,100,Input(AbilityDefinitionId.SustainedBlizzard,1,100,held:true));
            Step(ref s,101);
            Check("release during sustain preparation prevents area",s.phase==CastPhase.Ready&&!s.pending&&s.mana==100);
            var trap=CombatArea.Data.Create(default,1,ModifierId.None,AbilityDefinitionId.ProximityTrap,100);
            Check("trap cannot detonate merely by reaching arm tick",!trap.Advance(130)&&trap.initialized);
            trap.triggered=true;
            trap.detonate=136;
            Check("triggered trap honors final warning",!trap.Advance(135)&&trap.Advance(136)&&!trap.Advance(137));
            trap=CombatArea.Data.Create(default,1,ModifierId.None,AbilityDefinitionId.ProximityTrap,100);
            Check("untriggered trap expires without damage",!trap.Advance(400)&&!trap.initialized);
            var ring=CombatArea.Data.Create(default,1,ModifierId.None,AbilityDefinitionId.ExpandingRing,100);
            Check("ring waits through warning",!ring.Advance(117)&&ring.Advance(118)&&ring.radius==1);
            ring.Advance(148);
            Check("ring sweeps to outer edge before ending",ring.previousRadius==1&&ring.radius==4&&!ring.initialized);
            var returning=CombatProjectile.Data.Create(new ActorKey{id=1,life=1},1,AbilityId.Bolt,AbilityDefinitionId.ReturningBlade,ModifierId.None,
                Vector3.forward,10,0,p,p);
            returning.victims.Add(new ActorKey{id=2,life=1});
            var outbound=returning;
            Check("return opens exactly one new hit passage",returning.BeginReturn()&&returning.pass==1&&returning.victims.count==0&&!returning.BeginReturn()&&
                outbound.victims.count==1);
            var fan=AbilityDefinitions.Get(AbilityDefinitionId.FanShot);
            var directions=Enumerable.Range(0,3).Select(i=>CombatProjectile.EmissionDirection(Vector3.forward,fan,i)).ToArray();
            Check("fan is deterministic and symmetric",Mathf.Abs(Vector3.SignedAngle(directions[0],directions[2],Vector3.up)-20)<.001f&&
                directions[1]==Vector3.forward);
            Vector3 destination=p+Vector3.forward*10;
            Vector3 launch=p+Vector3.up;
            Vector3 velocity=CombatProjectile.BallisticVelocity(launch,destination,.6f),position=launch;
            for(int i=0;i<36;i++)
            {
                position+=velocity/60+Vector3.down*10/3600;
                velocity+=Vector3.down/3;
            }
            Check("ballistic trajectory reaches committed target at fuse",Vector3.Distance(position,destination)<.001f);

            fixture=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            SceneManager.SetActiveScene(fixture);
            var world=new GameObject("Ability next fixture").AddComponent<CombatWorld>();
            CombatActor Actor(string path,Vector3 point,uint id)
            {
                var obj=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                obj.transform.position=point;
                var a=obj.GetComponent<CombatActor>();
                a.RefreshReferences();
                a.Identity.id=new PredictedComponentID(new PredictedObjectID(id),0);
                a.State=CombatState.Initial();
                a.hurtbox.Bind();
                if(!CombatActor.Actors.Contains(a))CombatActor.Actors.Add(a);
                registered.Add(a);
                return a;
            }
            var source=Actor(ControllerContractValidator.PrefabPath,p,1);
            var first=Actor(CombatLabAuthoring.DummyPath,p+Vector3.forward*2,2);
            var second=Actor(CombatLabAuthoring.DummyPath,p+Vector3.forward*4,3);
            var behind=Actor(CombatLabAuthoring.DummyPath,p+Vector3.forward*8,4);
            var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position=p+new Vector3(0,1,6);
            wall.transform.localScale=new Vector3(4,3,.15f);
            Physics.SyncTransforms();
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var countField=typeof(CombatWorld).GetField("_hitCount",flags);
            var hitsField=typeof(CombatWorld).GetField("_hits",flags);
            var gather=typeof(CombatWorld).GetMethod("GatherActors",flags);
            gather.Invoke(world,null);
            CombatHit[] Hits()=>((CombatHit[])hitsField.GetValue(world)).Take((int)countField.GetValue(world)).ToArray();
            void Clear()
            {
                countField.SetValue(world,0);
                CombatQueries.BeginPass();
            }
            void Apply()
            {
                foreach(var hit in Hits())
                {
                    CombatEffects.Apply(ref hit.target.State,hit.damage,hit.slow,hit.stun,hit.knock,100);
                    ModifierEffects.Apply(ref hit.target.State,hit.modifier,hit.sourceKey,100);
                }
            }
            var shape=CombatShape.Ray(p+Vector3.up,p+Vector3.up+Vector3.forward*10,.15f);
            var pierce=AbilityDefinitions.Get(AbilityDefinitionId.PiercingBolt);
            VictimSet victims=default;
            Clear();
            int accepted=world.SegmentAttack(source,source.Key,1,pierce,shape,15,ModifierId.Stun,ref victims,out var blocker,out var failure);
            Check("piercing hits both enemies before solid wall",accepted==2&&blocker.world&&failure==CombatFailure.None&&Hits().Select(h=>h.target.ObjectId)
                .SequenceEqual(new uint[]{2,3}));
            Apply();
            Check("piercing applies damage and modifier without passing wall",first.State.damageReceived==15&&second.State.damageReceived==15&&behind.State
                .damageReceived==0&&first.State.stunUntil>100);
            Clear();
            world.SegmentAttack(source,source.Key,1,pierce,shape,15,ModifierId.None,ref victims,out _,out failure);
            Check("persistent projectile ledger prevents repeated tick damage",Hits().Length==0&&victims.count==2);
            Clear();
            VictimSet legacy=default;
            world.SegmentAttack(source,source.Key,2,AbilityDefinitions.Get(AbilityDefinitionId.ReferenceBolt),shape,15,ModifierId.None,ref legacy,out blocker,
                out failure);
            Check("reference projectile preserves first-contact behavior",Hits().Length==1&&blocker.actor==first);
            Clear();
            for(byte i=0;i<3;i++)
            {
                VictimSet pellet=default;
                world.SegmentAttack(source,source.Key,3,fan,shape,8,ModifierId.None,ref pellet,out _,out failure,emission:i);
            }
            var hitSet=new CombatHitSet();
            hitSet.Begin();
            Check("three pellets remain six distinct hits on two victims",Hits().Length==6&&Hits().All(h=>hitSet.Add(h)==CombatHitSet.Result.Added));
            var repeated=Hits()[0];
            Check("same pellet hit is still deduplicated",hitSet.Add(repeated)==CombatHitSet.Result.Duplicate);
            repeated.pass=1;
            Check("new return passage has distinct damage identity",hitSet.Add(repeated)==CombatHitSet.Result.Added);
            Clear();
            var cone=CombatShape.Cone(p+Vector3.up,Vector3.forward,6,2,70);
            bool Contains(CombatShape volume,CombatActor actor)
            {
                Physics.SyncTransforms();
                CombatQueries.BeginPass();
                int n=CombatQueries.Query(volume,source,null,-1,out var why);
                return why==CombatFailure.None&&Enumerable.Range(0,n).Any(i=>CombatQueries.Contact(i).actor==actor);
            }
            first.transform.position=p+new Vector3(2.7f,0,4);
            Check("cone includes actor inside angular boundary",Contains(cone,first));
            first.transform.position=p+new Vector3(3.5f,0,4);
            Check("cone rejects actor beyond angular boundary",!Contains(cone,first));
            first.transform.position=p+Vector3.back*2;
            Check("cone does not hit behind caster",!Contains(cone,first));
            var band=CombatShape.Ring(p+Vector3.up,1.75f,2.25f,2);
            first.transform.position=p;
            Check("ring leaves its interior safe",!Contains(band,first));
            first.transform.position=p+Vector3.forward*2;
            Check("ring strikes the actual band",Contains(band,first));
            first.transform.position=p+Vector3.up*4+Vector3.forward*2;
            Check("ring respects floor separation",!Contains(band,first));
            first.transform.position=p+Vector3.forward*2;
            Physics.SyncTransforms();
            Clear();
            var home=world.HomingTarget(source,p+Vector3.up,Vector3.forward,out failure);
            Check("homing chooses closest stable frontal target",home.Same(first.Key)&&failure==CombatFailure.None);
            Check("armed trap sees eligible nearby target",world.AreaTrigger(source,p+Vector3.up+Vector3.forward*.9f,out failure));
            var cover=GameObject.CreatePrimitive(PrimitiveType.Cube);
            cover.transform.position=p+new Vector3(0,1,1.4f);
            cover.transform.localScale=new Vector3(4,3,.1f);
            Physics.SyncTransforms();
            Clear();
            Check("trap trigger respects intervening world",!world.AreaTrigger(source,p+Vector3.up+Vector3.forward*.9f,out failure));
            UnityEngine.Object.DestroyImmediate(cover);
            Physics.SyncTransforms();
            Clear();
            foreach(var key in new[]{AbilityDefinitionId.Slash,AbilityDefinitionId.ChargedSlash,AbilityDefinitionId.Thrust,AbilityDefinitionId.LungeThrust,
                AbilityDefinitionId.WeaponSpin})
            {
                var weapon=AbilityDefinitions.Get(key);
                Check(key+" uses shared swept capsule",weapon.arc&&AbilityDefinitions.WeaponShape(weapon,p+Vector3.up,Vector3.forward,.5f).kind==ShapeKind
                    .Capsule);
            }
            var thrust=AbilityDefinitions.Get(AbilityDefinitionId.Thrust);
            var extended=AbilityDefinitions.WeaponShape(thrust,p+Vector3.up,Vector3.forward,.5f);
            var retracted=AbilityDefinitions.WeaponShape(thrust,p+Vector3.up,Vector3.forward,0);
            Check("spear thrust extends along aim instead of rotating",Mathf.Abs(extended.end.z-p.z-3.2f)<.001f&&extended.end.x==retracted.end.x&&extended.end
                .z>retracted.end.z);
            var breath=AbilityDefinitions.Get(AbilityDefinitionId.ConeBreath);
            Check("breath emits travelling bounded orbs",breath.Delivery==AbilityDelivery.Projectile&&breath.EmissionCount==3&&breath.ProjectileLifetime==24&&
                breath.spec.speed==15&&breath.spec.range==6);
            s=Equipped(AbilityDefinitionId.ConeBreath);
            Step(ref s,100,Input(AbilityDefinitionId.ConeBreath,1,100,held:true));
            Step(ref s,117,new CombatInput{channelHeld=true});
            Check("breath does not emit between pulses",!s.pending);
            Step(ref s,118,new CombatInput{channelHeld=true});
            Check("breath emits on pulse deadline",s.pending&&s.pulses==1&&s.pendingDamage==3);
            var orb=CombatProjectile.Data.Create(default,1,AbilityId.Channel,AbilityDefinitionId.ConeBreath,ModifierId.Bind,Vector3.forward,3,0,p+Vector3.up,
                p+Vector3.forward*6,1);
            Check("orb retains its pulse and modifier independently of channel",orb.pulse==1&&orb.left==24&&orb.modifier==ModifierId.Bind);
            var pulseHit=new CombatHit{sourceKey=source.Key,targetKey=first.Key,activation=1,ability=AbilityId.Channel,definition=AbilityDefinitionId
                .ConeBreath,pulse=1};
            hitSet.Begin();
            hitSet.Add(pulseHit);
            pulseHit.pulse=2;
            Check("next orb pulse has a separate hit identity",hitSet.Add(pulseHit)==CombatHitSet.Result.Added);
            source.State=Equipped(AbilityDefinitionId.SustainedBlizzard);
            source.State.ability=AbilityId.Channel;
            source.State.definition=AbilityDefinitionId.SustainedBlizzard;
            source.State.phase=CastPhase.Channel;
            source.State.activations=1;
            source.State.aim=p+Vector3.forward*5;
            var followingObject=new GameObject("Following blizzard fixture");
            var following=followingObject.AddComponent<CombatArea>();
            following.transform.position=p+Vector3.forward*2;
            following.Initialize(CombatArea.Data.Create(source.Key,1,ModifierId.None,AbilityDefinitionId.SustainedBlizzard,100));
            var beforeFollow=following.transform.position;
            following.Step(world,101);
            var afterFollow=following.transform.position;
            Check("held blizzard approaches cursor at three units per second",afterFollow.z>beforeFollow.z&&Vector3.Distance(beforeFollow,afterFollow)<=.0501f);
            following.Step(world,101);
            Check("repeated area tick cannot move blizzard twice",following.transform.position==afterFollow);
            source.State.aim=new Vector3(float.NaN,0,0);
            following.Step(world,102);
            Check("invalid cursor cannot move blizzard",following.transform.position==afterFollow);
            UnityEngine.Object.DestroyImmediate(followingObject);
            first.State=CombatState.Initial();
            Clear();
            s=Equipped(AbilityDefinitionId.LimitedTurnBeam);
            Step(ref s,100,Input(AbilityDefinitionId.LimitedTurnBeam,1,100,held:true));
            Step(ref s,101,new CombatInput{channelHeld=true,validAim=true,point=p+Vector3.right*5});
            Check("beam aim obeys per-tick angular ceiling",Vector3.Angle(Vector3.forward,s.direction)<=1.501f&&Vector3.Angle(Vector3.forward,s
                .direction)>1.4f);
            source.State=s;
            typeof(CombatWorld).GetMethod("RayAttack",flags).Invoke(world,new object[]{source});
            Check("world does not overwrite limited beam direction",Vector3.Angle(Vector3.forward,source.State.direction)<=1.501f);

            source.transform.position=p;
            var capsule=source.GetComponent<CharacterController>();
            var moving=new CapsuleMotor.MoveState{spawn=p,facing=Vector3.forward,combat=CombatState.Initial()};
            s=Equipped(AbilityDefinitionId.LungeThrust);
            for(ulong tick=100;tick<112;tick++)
            {
                Step(ref s,tick,tick==100?Input(AbilityDefinitionId.LungeThrust,1,100):default);
                CapsuleSimulation.Step(capsule,new CapsuleMotor.MoveInput{hasSample=true},ref moving,1f/60,ControllerContract.WorldMask,AbilitySimulation
                    .Movement(s,tick));
            }
            Check("lunge displacement is applied through motor",Mathf.Abs(source.transform.position.z-p.z-1.2f)<.02f);
            source.transform.position=p;
            moving=new CapsuleMotor.MoveState{spawn=p,facing=Vector3.forward,combat=CombatState.Initial()};
            wall.transform.position=p+new Vector3(0,1,1);
            Physics.SyncTransforms();
            s=Equipped(AbilityDefinitionId.LungeThrust);
            for(ulong tick=100;tick<112;tick++)
            {
                Step(ref s,tick,tick==100?Input(AbilityDefinitionId.LungeThrust,1,100):default);
                CapsuleSimulation.Step(capsule,new CapsuleMotor.MoveInput{hasSample=true},ref moving,1f/60,ControllerContract.WorldMask,AbilitySimulation
                    .Movement(s,tick));
            }
            Check("world collision limits lunge without teleport",source.transform.position.z-p.z<.7f&&source.transform.position.z>=p.z);
            CheckAcceptance(world, source, first, second, behind, wall, p, Check);
            motion.progress=new float[]{0,.1f,1};
            profile.lungeMotion=motion;
            CombatContract.Install(profile);
            string identity=CombatContract.Identity;
            motion.progress[1]=.9f;
            Check("installed motion curve owns immutable samples",Mathf.Abs(AbilityDefinitions.MotionProgress(.5f)-.1f)<.0001f);
            CombatContract.Install(profile);
            Check("motion changes alter configuration identity",CombatContract.Identity!=identity);
            motion.progress=new float[]{0,.8f,.2f,1};
            bool invalid=false;
            try
            {
                motion.Validate();
            }
            catch(InvalidOperationException)
            {
                invalid=true;
            }
            Check("backward root motion rejected",invalid);
        }
        catch (Exception error)
        {
            cases.Add(("setup/runtime " + error, false));
        }
        finally
        {
            foreach(var actor in registered)CombatActor.Actors.Remove(actor);
            if(fixture.IsValid()&&fixture.isLoaded)EditorSceneManager.CloseScene(fixture,true);
            if(originalScene.IsValid()&&originalScene.isLoaded)SceneManager.SetActiveScene(originalScene);
            CombatContract.Install(original);
            UnityEngine.Object.DestroyImmediate(profile);
            UnityEngine.Object.DestroyImmediate(motion);
            Physics.SyncTransforms();
        }
        Directory.CreateDirectory("TestResults");
        File.WriteAllLines("TestResults/ability-next-checks.txt",cases.Select(c=>(c.pass?"PASS ":"FAIL ")+c.name));
        using(var xml=XmlWriter.Create("TestResults/ability-next-checks.xml",new XmlWriterSettings{Indent=true}))
        {
            xml.WriteStartElement("testsuite");
            xml.WriteAttributeString("name","AbilityNext");
            xml.WriteAttributeString("tests",cases.Count.ToString());
            xml.WriteAttributeString("failures",cases.Count(c=>!c.pass).ToString());
            foreach(var c in cases)
            {
                xml.WriteStartElement("testcase");
                xml.WriteAttributeString("name",c.name);
                if(!c.pass)xml.WriteElementString("failure",c.name);
                xml.WriteEndElement();
            }
            xml.WriteEndElement();
        }
        if(cases.Any(c=>!c.pass))throw new InvalidOperationException(string.Join("\n",cases.Where(c=>!c.pass).Select(c=>c.name)));
        return cases.Count+" next ability checks passed";
    }

    // Exercise the delivery path, not just the catalogue values. These fixtures do not
    // claim network/reconciliation or visual acceptance; those require two live peers.
    static void CheckAcceptance(CombatWorld world, CombatActor source, CombatActor target,
        CombatActor second, CombatActor behind, GameObject wall, Vector3 origin, Action<string, bool> check)
    {
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var melee = typeof(CombatWorld).GetMethod("MeleeAttack", flags);
        var hitCount = typeof(CombatWorld).GetField("_hitCount", flags);
        var hits = (CombatHit[])typeof(CombatWorld).GetField("_hits", flags).GetValue(world);
        var capsule = source.GetComponent<CharacterController>();
        void Place(Vector3 point)
        {
            capsule.enabled = false;
            source.transform.position = point;
            capsule.enabled = true;
            Physics.SyncTransforms();
        }
        void Clear()
        {
            hitCount.SetValue(world, 0);
            CombatQueries.BeginPass();
        }
        int Sweep(AbilityDefinition definition)
        {
            int delivered = 0;
            for (ulong tick = 100; tick < 100u + (ulong)definition.spec.active; tick++)
            {
                Clear();
                melee.Invoke(world, new object[] { source, tick });
                int count = (int)hitCount.GetValue(world);
                for (int i = 0; i < count; i++)
                    if (hits[i].target == target) delivered += hits[i].damage;
                // Repeating the same query may not repeat a victim's damage.
                melee.Invoke(world, new object[] { source, tick });
                check(definition.key + " repeated weapon pass is inert at " + tick,
                    (int)hitCount.GetValue(world) == count && CombatQueries.Overflows == 0);
            }
            return delivered;
        }
        CombatState Active(AbilityDefinition definition)
        {
            var state = CombatState.Initial();
            state.equipped = state.ability = AbilityId.Strike;
            state.equippedDefinition = state.definition = definition.key;
            state.phase = CastPhase.Active;
            state.phaseUntil = 100u + (ulong)definition.spec.active;
            state.activations = 1;
            state.pendingDamage = definition.spec.damage;
            state.direction = Vector3.forward;
            return state;
        }

        Place(origin);
        target.transform.position = origin + Vector3.forward * 1.2f;
        second.transform.position = origin + Vector3.right * 20;
        behind.transform.position = origin + Vector3.back * 20;
        target.State = CombatState.Initial();
        wall.transform.position = origin + new Vector3(0, 1, .6f);
        foreach (var key in new[] { AbilityDefinitionId.Slash, AbilityDefinitionId.ChargedSlash,
            AbilityDefinitionId.Thrust, AbilityDefinitionId.LungeThrust, AbilityDefinitionId.WeaponSpin })
        {
            var definition = AbilityDefinitions.Get(key);
            wall.SetActive(false);
            Physics.SyncTransforms();
            source.State = Active(definition);
            var entering = source.State;
            int damage = Sweep(definition);
            check(key + " damages a stationary victim exactly once across its active window",
                damage == definition.spec.damage && source.State.victims.count == 1);
            source.State = entering;
            check(key + " restored entering state reproduces the complete weapon result",
                Sweep(definition) == damage && source.State.victims.count == 1);
            wall.SetActive(true);
            Physics.SyncTransforms();
            source.State = entering;
            check(key + " cannot damage a victim through a solid wall",
                Sweep(definition) == 0 && source.State.victims.count == 0);
        }
        wall.SetActive(false);

        var bound = CombatState.Initial();
        ModifierEffects.Apply(ref bound, ModifierId.Bind, source.Key, 100);
        var moving = new CapsuleMotor.MoveState { spawn = origin, facing = Vector3.forward,
            combat = bound, grounded = true, coyote = .1f, dashLeft = .1f, jumpBuffer = .1f };
        Place(origin);
        for (uint sequence = 1; sequence <= 10; sequence++)
            CapsuleSimulation.Step(capsule, new CapsuleMotor.MoveInput { hasSample = true,
                move = Vector2.up, run = true, jumpSequence = sequence, dashSequence = sequence },
                ref moving, 1f / 60, ControllerContract.WorldMask, AbilitySimulation.Movement(bound, 100 + sequence));
        var delta = source.transform.position - origin;
        check("bound motor rejects run jump dash and clears pending locomotion",
            new Vector2(delta.x, delta.z).magnitude < .002f && moving.jumpActivations == 0 &&
            moving.dashActivations == 0 && moving.jumpBuffer == 0 && moving.dashLeft == 0);
        Place(origin + Vector3.up * 2);
        moving = new CapsuleMotor.MoveState { spawn = origin, facing = Vector3.forward, combat = bound };
        CapsuleSimulation.Step(capsule, new CapsuleMotor.MoveInput { hasSample = true }, ref moving,
            1f / 60, ControllerContract.WorldMask, AbilitySimulation.Movement(bound, 101));
        check("bound airborne actor still falls under gravity",
            source.transform.position.y < origin.y + 2 && moving.vertical < 0);
        Place(origin);
        var lunge = Active(AbilityDefinitions.Get(AbilityDefinitionId.LungeThrust));
        lunge.bindUntil = bound.bindUntil;
        lunge.skillDisplacement = Vector3.forward * .1f;
        moving = new CapsuleMotor.MoveState { spawn = origin, facing = Vector3.forward, combat = lunge };
        CapsuleSimulation.Step(capsule, new CapsuleMotor.MoveInput { hasSample = true }, ref moving,
            1f / 60, ControllerContract.WorldMask, AbilitySimulation.Movement(lunge, 101));
        check("bind suppresses a committed lunge in the actual motor",
            Mathf.Abs(source.transform.position.z - origin.z) < .002f);

        var breath = AbilityDefinitions.Get(AbilityDefinitionId.ConeBreath);
        var state = CombatState.Initial();
        state.equipped = AbilityId.Channel;
        state.equippedDefinition = breath.key;
        var press = new CombatInput { count = 1, channelHeld = true, validAim = true,
            point = origin + Vector3.forward * 5,
            a = new CombatCommand { ability = AbilityId.Channel, definition = breath.key, life = 1,
                sequence = 1, tick = 100, trigger = TriggerKind.Press, validAim = true,
                point = origin + Vector3.forward * 5 } };
        var pulseTicks = new List<ulong>();
        for (ulong tick = 100; tick <= 137; tick++)
        {
            AbilitySimulation.Begin(ref state, tick == 100 ? press : new CombatInput { channelHeld = tick < 137 },
                true, tick, origin, false, false, false, 97);
            if (state.pending) pulseTicks.Add(tick);
        }
        check("breath emits only on its eighteen tick deadlines before release",
            pulseTicks.SequenceEqual(new ulong[] { 118, 136 }) && state.pulses == 2);
        check("breath release stops subsequent emissions", !state.pending && state.phase != CastPhase.Channel);
        var ledger = new CombatHitSet();
        ledger.Begin();
        bool unique = true;
        for (uint pulse = 1; pulse <= 2; pulse++)
            for (byte emission = 0; emission < 3; emission++)
            {
                var hit = new CombatHit { sourceKey = source.Key, targetKey = target.Key, activation = 1,
                    ability = AbilityId.Channel, definition = breath.key, pulse = pulse, emission = emission };
                unique &= ledger.Add(hit) == CombatHitSet.Result.Added && ledger.Add(hit) == CombatHitSet.Result.Duplicate;
            }
        check("each breath orb has one hit identity and later pulses remain distinct", unique);
        check("breath directions span seventy degrees with a central orb",
            Vector3.Angle(CombatProjectile.EmissionDirection(Vector3.forward, breath, 0),
                CombatProjectile.EmissionDirection(Vector3.forward, breath, 2)) > 69.999f &&
            CombatProjectile.EmissionDirection(Vector3.forward, breath, 1) == Vector3.forward);

        var area = CombatArea.Data.Create(source.Key, 1, ModifierId.Bind, AbilityDefinitionId.SustainedBlizzard, 100);
        var enteringArea = area;
        var observed = new List<ulong>();
        for (ulong tick = 101; tick <= 310; tick++) if (area.Advance(tick)) observed.Add(tick);
        var expected = new ulong[] { 160, 190, 220, 250, 280, 310 };
        check("sustained area visits every exact pulse including its final tick", observed.SequenceEqual(expected));
        var replay = enteringArea;
        var replayed = new List<ulong>();
        for (ulong tick = 101; tick <= 310; tick++) if (replay.Advance(tick)) replayed.Add(tick);
        check("restored area reproduces pulse sequence and terminal state",
            replayed.SequenceEqual(observed) && JsonUtility.ToJson(replay) == JsonUtility.ToJson(area));
        check("example area rejects a dead owner or a different life",
            !enteringArea.CanContinue(source.Key, false) &&
            !enteringArea.CanContinue(new ActorKey { id = source.Key.id, life = source.Key.life + 1 }, true));
        check("expired area cannot emit again", !area.Advance(311) && !area.initialized);
        Clear();
    }
}
