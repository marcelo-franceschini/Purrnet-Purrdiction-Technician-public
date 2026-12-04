#if CAPSULE_SMOKE_TESTS
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections;
using System.Collections.Generic;
using PurrNet;
using PurrNet.Packing;
using PurrNet.Prediction;
using PurrNet.Modules;
using PurrNet.Transports;
using UnityEngine;

namespace CapsuleGame.Combat
{
    // Deliberately bypasses client sanitization, using the real installed input
    // RPC. The server and its normal receiver are never modified for acceptance.
    public static class AuthorityAttackScenario
    {
        [Serializable] public sealed class Request
        {
            public int id;
            public string kind;
        }
        [Serializable] public sealed class Report
        {
            public int requestId,packets,ticks,entries;
            public uint sequence,targetObject;
            public ulong firstTick;
            public string kind,targetOwner,error;
            public bool invoked;
        }
        static Report _report=new Report();
        static MethodInfo _send;
        static readonly MethodInfo RecordUpload = typeof(PredictionManager).GetMethod("RecordUploadedInputs", BindingFlags.Instance|BindingFlags.NonPublic);
        static readonly Type SpanType = typeof(PredictionManager).GetNestedType("InputHistorySpan", BindingFlags.NonPublic);

        static void RememberUpload(PredictionManager manager, ulong tick, PredictedComponentID id, BitPacker raw)
        {
            if (RecordUpload == null || SpanType == null) throw new InvalidOperationException("Installed upload history API unavailable");
            object span = Activator.CreateInstance(SpanType);
            SpanType.GetField("id").SetValue(span, id);
            SpanType.GetField("bitOrigin").SetValue(span, 0);
            SpanType.GetField("bitLength").SetValue(span, raw.positionInBits);
            var spans = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(SpanType));
            spans.Add(span);
            // The package retains the first upload per tick, matching the server's
            // first-packet rule. Keep the exact RAW bits, including malformed
            // values: server sanitization can then be decoded as a patch against
            // the upload just as for the normal client uploader.
            RecordUpload.Invoke(manager, new object[]{tick,raw,spans});
        }
        public static bool Enabled=>CapsuleSmokeAgent.Argument("-capsuleSecurity")=="1";
        public static void Reset()
        {
            _report=new Report();
            _send=null;
        }
        public static Report Snapshot()=>_report;
        public static bool Read(CapsuleMotor.MoveState state,ref CapsuleMotor.MoveInput input)
        {
            if(!Enabled)return false;
            input=new CapsuleMotor.MoveInput{hasSample=true,jumpSequence=state.jumpConsumed,dashSequence=state.dashConsumed};
            return true;
        }
        public static void Update(string role,string directory)
        {
            if(!Enabled||role!="client2"||!CapsuleMotor.Local)return;
            string path=Path.Combine(directory,"attack.json");
            if(!File.Exists(path))return;
            Request request;
            try
            {
                request=JsonUtility.FromJson<Request>(File.ReadAllText(path));
            }
            catch(IOException)
            {
                return;
            }
            if(request==null||request.id<=_report.requestId)return;
            _report=new Report{requestId=request.id,kind=request.kind};
            try
            {
                var pawn=CapsuleMotor.Local;
                var manager=pawn.predictionManager;
                var state=pawn.Snapshot;
                var victim=UnityEngine.Object.FindObjectsByType<CapsuleMotor>().First(p=>p!=pawn&&!p.isOwner);
                var target=GameObject.Find("Near Target B").GetComponent<CombatActor>();
                var id=pawn.id;
                var input=new CapsuleMotor.MoveInput{hasSample=true,jumpSequence=state.jumpConsumed,dashSequence=state.dashConsumed};
                ulong first=manager.localTick+12;
                uint sequence=unchecked(state.combat.consumed+1),ticks=1;
                int entries=1,repeats=1;
                var command=new CombatCommand{sequence=sequence,life=state.combat.life,tick=first,ability=state.combat.equipped,definition=state.combat
                    .equippedDefinition,trigger=TriggerKind.Press,point=target.transform.position,validAim=true};
                switch(request.kind)
                {
                    case "forged-server-frame":
                        var original=typeof(PredictionManager).GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).Single(m=>m.Name
                            .StartsWith("SendFrameToRemote_Original_",StringComparison.Ordinal));
                        int frameRpc=int.Parse(original.Name.Substring(original.Name.LastIndexOf('_')+1));
                        using(var frame=new BitPacker(32))
                        {
                            var packet=RPCModule.BuildRawRPC(manager.id,manager.sceneId,frameRpc,frame);
                            packet.header.senderId=PlayerID.Server;
                            packet.header.targetId=PlayerID.Server;
                            NetworkManager.main.SendToServer(packet,Channel.ReliableOrdered);
                        }
                        _report.invoked=true;
                        _report.packets=1;
                        _report.targetOwner="spoofed-server";
                        return;
                    case "nan-movement":input.move=new Vector2(float.NaN,float.PositiveInfinity);break;
                    case "extreme-movement":input.move=new Vector2(float.MaxValue,float.MaxValue);input.run=true;break;
                    case "malformed-trigger":command.trigger=(TriggerKind)255;input.combat=new CombatInput{count=1,a=command};break;
                    case "replay-flood":repeats=256;command.trigger=(TriggerKind)255;input.combat=new CombatInput{count=1,a=command};break;
                    case "oversized-batch":input.combat=new CombatInput{count=255,a=command,channelHeld=true,chargeHeld=true};break;
                    case "nan-aim":command.point.x=float.NaN;input.combat=new CombatInput{count=1,a=command};break;
                    case "infinite-aim":command.point.z=float.PositiveInfinity;input.combat=new CombatInput{count=1,a=command};break;
                    case "coordinate-aim":command.point.x=4097;input.combat=new CombatInput{count=1,a=command};break;
                    case "wrong-life":command.life+=999;input.combat=new CombatInput{count=1,a=command};break;
                    case "expired-command":command.tick=first-100;input.combat=new CombatInput{count=1,a=command};break;
                    case "future-command":command.tick=first+1;input.combat=new CombatInput{count=1,a=command};break;
                    case "sequence-jump":command.sequence+=ControllerContract.MaxActionAdvance+1;input.combat=new CombatInput{count=1,a=command};break;
                    case "retired-shield":command.ability=AbilityId.Shield;input.combat=new CombatInput{count=1,a=command};break;
                    case "not-equipped":command.ability=AbilityId.Ray;command.definition=AbilityDefinitionId.PrecisionRay;input.combat=new CombatInput{count=1,
                        a=command};break;
                    case "wrong-owner":id=victim.id;input.move=Vector2.right;input.run=true;input.jumpSequence=unchecked(victim.Snapshot.jumpConsumed+1);input
                        .dashSequence=unchecked(victim.Snapshot.dashConsumed+1);ticks=16;break;
                    case "unknown-entity":id=new PredictedComponentID(new PredictedObjectID(uint.MaxValue),0);input.move=Vector2.right;break;
                    case "outer-window":ticks=33;break;
                    case "outer-overflow":first=ulong.MaxValue-2;ticks=32;break;
                    case "outer-future":first+=10000;input.move=Vector2.right;break;
                    case "claimed-modifier":command.modifier=ModifierId.DamageOverTime;input.combat=new CombatInput{count=1,a=command};break;
                    case "legal-control":command.point=GameObject.Find("Near Target A").transform.position;input.combat=new CombatInput{count=1,
                        a=command};break;
                    case "duplicate-roster":entries=16;input.combat=new CombatInput{count=1,a=command};break;
                    case "four-presses":
                        input.combat.count=4;
                        for(int n=0;n<4;n++)
                        {
                            var c=command;
                            c.sequence=unchecked(sequence+(uint)n);
                            c.point=GameObject.Find("Near Target A").transform.position;
                            input.combat.Set(n,c);
                        }
                        break;
                    case "cooldown-burst":ticks=32;input.combat=new CombatInput{count=1,a=command};break;
                    case "repeated-command":ticks=32;input.combat=new CombatInput{count=1,a=command};break;
                    case "counter-burst":ticks=32;input.jumpSequence=unchecked(state.jumpConsumed+1025);input.dashSequence=unchecked(state
                        .dashConsumed+1025);break;
                    case "local-state":
                        pawn.currentState.combat.health=1;
                        pawn.currentState.combat.mana=9999;
                        pawn.currentState.combat.shield=9999;
                        pawn.currentState.combat.activations+=1000;
                        pawn.currentState.combat.selectedModifier=ModifierId.DamageOverTime;
                        pawn.currentState.combat.cooldowns.bolt=0;
                        target.State.health=1;
                        target.State.shield=9999;
                        var cc=pawn.GetComponent<CharacterController>();
                        cc.enabled=false;
                        pawn.transform.position+=Vector3.right*15;
                        cc.enabled=true;
                        _report.invoked=true;
                        return;
                    case "local-delete-other":manager.hierarchy.Delete(victim);_report.targetObject=victim.id.objectId;_report.invoked=true;return;
                    case "local-projectile":
                        var created=manager.hierarchy.Create(CombatWorld.Current.projectilePrefab,pawn.transform.position+Vector3.up,Quaternion.identity,pawn
                            .owner);
                        if(!created.HasValue||!created.Value.TryGetComponent(manager,out CombatProjectile shot)
                            )throw new InvalidOperationException("Local test projectile did not spawn");
                        shot.Initialize(new CombatProjectile.Data{source=pawn.GetComponent<CombatActor>().Key,activation=999999,ability=AbilityId.Bolt,
                            modifier=ModifierId.DamageOverTime,damage=9999,left=72,initialized=true,direction=AbilitySimulation.Direction(pawn.transform
                            .position,target.transform.position)});
                        _report.targetObject=shot.id.objectId;
                        _report.invoked=true;
                        return;
                    default:throw new InvalidOperationException("Unknown attack case "+request.kind);
                }
                // PurrNet's postprocessor exposes the network wrapper publicly;
                // the private *_Original_* method executes a local receiver and
                // would not constitute an adversarial network test.
                _send??=typeof(PredictionManager).GetMethod("SendInputToServer",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance)??
                    throw new InvalidOperationException("Installed RPC wrapper unavailable");
                using var payload=new BitPacker(4096);
                for(uint n=0;n<ticks&&n<32;n++)
                {
                    var current=input;
                    if(request.kind=="cooldown-burst")
                    {
                        var c=command;
                        c.sequence=unchecked(sequence+n);
                        c.tick=first+n;
                        current.combat.a=c;
                    }
                    using var raw=new BitPacker(512);
                    Packer<bool>.Write(raw,true);
                    Packer<CapsuleMotor.MoveInput>.Write(raw,current);
                    if(id.Equals(pawn.id)&&request.kind!="outer-future"&&request.kind!="outer-overflow"&&ticks<=32)
                        RememberUpload(manager,first+n,id,raw);
                    using var wire=new BitPacker(1024);
                    if(n>0)Packer<bool>.Write(wire,false);
                    for(int e=0;e<entries;e++)
                    {
                        Packer<PredictedComponentID>.Write(wire,id);
                        Packer<bool>.Write(wire,false);
                        Packer<bool>.Write(wire,false);
                        Packer<PackedUInt>.Write(wire,(uint)raw.positionInBits);
                        wire.WriteBitsWithoutConsumingIt(raw,raw.positionInBits);
                    }
                    payload.WriteBits(0,10);
                    Packer<PackedUInt>.Write(payload,(uint)wire.positionInBits);
                    Packer<PackedUInt>.Write(payload,(uint)entries);
                    payload.WriteBitsWithoutConsumingIt(wire,wire.positionInBits);
                }
                var send=payload.positionInBytes>800?typeof(PredictionManager).GetMethod("SendInputToServerFragmented",BindingFlags.Public|BindingFlags
                    .NonPublic|BindingFlags.Instance):_send;
                if(send==null)throw new InvalidOperationException("Installed fragmented RPC wrapper unavailable");
                for(int repeat=0;repeat<repeats;repeat++)send.Invoke(manager,new object[]{first,ticks,manager.verifiedServerTick,payload,default(RPCInfo)});
                _report.invoked=true;
                _report.packets=repeats;
                _report.ticks=(int)ticks;
                _report.entries=entries;
                _report.firstTick=first;
                _report.sequence=sequence;
                _report.targetObject=id.objectId;
                _report.targetOwner=id.Equals(victim.id)?victim.owner.ToString():pawn.owner.ToString();
            }
            catch(Exception error)
            {
                _report.error=error.ToString();
            }
        }
    }
}
#endif
