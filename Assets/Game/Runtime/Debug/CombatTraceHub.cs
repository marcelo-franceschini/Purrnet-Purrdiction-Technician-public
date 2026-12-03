#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
using System;
using PurrNet;
using PurrNet.Modules;
using PurrNet.Packing;
using PurrNet.Transports;
using CapsuleGame.Combat;
using UnityEngine;

namespace CapsuleGame.Combat
{
    [Serializable]
    public struct CombatTraceRecord : IPackedAuto
    {
        public uint session,actor,life,activation,target,targetLife,ordinal;
        public ulong tick;
        public double historyTick,colliderTick;
        public AbilityId ability;
        public AbilityDefinitionId definition;
        public uint pulse;
        public byte emission,pass;
        public CombatFailure failure;
        public CombatShape shape,targetShape;
        public Vector3 point,normal;
        public float distance;
        public bool server,hasContact,historical,hasTargetShape,effect;
        public int damage,health,shield;
    }
    public struct CombatTracePacket : IPackedAuto
    {
        public byte count;
        public CombatTraceRecord first,second;
        public uint dropped;
    }
    [RegisterNetworkType(typeof(CombatTracePacket))]
    public static class CombatTraceHub
    {
        public const int Capacity=256;
        static readonly CombatTraceRecord[] Ring=new CombatTraceRecord[Capacity], Pending=new CombatTraceRecord[Capacity];
        static int _head,_count,_pendingRead,_pendingCount;
        struct OrdinalKey
        {
            public uint actor,life,activation,ordinal;
        }
        static readonly OrdinalKey[] Ordinals=new OrdinalKey[CombatContract.MaxActors+CombatContract.MaxBolts+CombatContract.MaxAreas];
        static int _ordinalCount;
        static uint _session;
        static ulong _tick=ulong.MaxValue;
        static NetworkManager _network;
        static CombatWorld _world;
        static float _nextSend;
        public static bool Enabled=true;
        public static uint Dropped {get;private set;}
        public static int Count=>_count;
        public static CombatTraceRecord Newest(int offset)=>Ring[(_head-1-Mathf.Clamp(offset,0,Mathf.Max(0,_count-1))+Capacity)%Capacity];
        public static void Attach(CombatWorld world)
        {
            Detach(_world);
            _world=world;
            _network=UnityEngine.Object.FindAnyObjectByType<NetworkManager>();
            _head=_count=_pendingRead=_pendingCount=0;
            Dropped=0;
            _tick=ulong.MaxValue;
            _nextSend=0;
            Enabled=true;
            if(_network)_network.Subscribe<CombatTracePacket>(Receive,false);
#if !UNITY_SERVER
            if(!Application.isBatchMode&&!UnityEngine.Object.FindAnyObjectByType<CombatDebugView>()
                )new GameObject("Combat Query Diagnostics").AddComponent<CombatDebugView>();
#endif
        }
        public static void Detach(CombatWorld world)
        {
            if(_world!=world)return;
            if(_network)_network.Unsubscribe<CombatTracePacket>(Receive,false);
            _world=null;
            _network=null;
        }
        static void Receive(PlayerID sender,CombatTracePacket packet,bool asServer)
        {
            if(asServer||!sender.isServer||packet.count>2)return;
            Dropped=System.Math.Max(Dropped,packet.dropped);
            if(packet.count>0)StoreReceived(packet.first);
            if(packet.count>1)StoreReceived(packet.second);
        }
        static void StoreReceived(in CombatTraceRecord record)
        {
            if(!record.server||!_world||!_world.predictionManager||record.session!=_world.predictionManager.sessionSeed)return;
            Store(record);
        }
        static void ResetForSession(uint session)
        {
            if(_session==session)return;
            _session=session;
            _tick=ulong.MaxValue;
            _head=_count=_pendingRead=_pendingCount=_ordinalCount=0;
            Dropped=0;
        }
        static bool Same(CombatTraceRecord a,CombatTraceRecord b)=>a.session==b.session&&a.actor==b.actor&&a.life==b.life&&a.activation==b.activation&&a.tick==b
            .tick&&a.ordinal==b.ordinal&&a.server==b.server;
        public static void BeginPass()
        {
            if(_world&&_world.predictionManager)ResetForSession(_world.predictionManager.sessionSeed);
            _ordinalCount=0;
        }
        static uint NextOrdinal(in CombatTraceRecord record)
        {
            for(int i=0;i<_ordinalCount;i++)
                if(Ordinals[i].actor==record.actor&&Ordinals[i].life==record.life&&Ordinals[i].activation==record.activation)return ++Ordinals[i].ordinal;
            if(_ordinalCount==Ordinals.Length)
            {
                Dropped++;
                return 0;
            }
            Ordinals[_ordinalCount++]=new OrdinalKey {actor=record.actor,life=record.life,activation=record.activation,ordinal=1};
            return 1;
        }
        public static bool TryCounterpart(in CombatTraceRecord record,out CombatTraceRecord counterpart)
        {
            for(int i=0;i<_count;i++)
            {
                var other=Newest(i);
                if(other.server!=record.server&&other.session==record.session&&other.actor==record.actor&&other.life==record.life&&
                    other.activation==record.activation&&other.tick==record.tick&&other.ordinal==record.ordinal)
                {
                    counterpart=other;
                    return true;
                }
            }
            counterpart=default;
            return false;
        }
        public static bool Equivalent(in CombatTraceRecord a,in CombatTraceRecord b)
        {
            if(a.definition!=b.definition||a.pulse!=b.pulse||a.emission!=b.emission||a.pass!=b.pass||a.effect!=b.effect||a.failure!=b.failure||a.target!=b
                .target||a.targetLife!=b.targetLife||a.hasContact!=b.hasContact)return false;
            if(a.effect)return a.damage==b.damage&&a.health==b.health&&a.shield==b.shield;
            return a.shape.kind==b.shape.kind&&a.shape.mask==b.shape.mask&&a.shape.swept==b.shape.swept&&
                (a.shape.origin-b.shape.origin).sqrMagnitude<=.0001f&&(a.shape.end-b.shape.end).sqrMagnitude<=.0001f&&
                (a.shape.extents-b.shape.extents).sqrMagnitude<=.000001f&&Mathf.Abs(a.shape.radius-b.shape.radius)<=.0001f&&
                Mathf.Abs(a.shape.innerRadius-b.shape.innerRadius)<=.0001f&&Mathf.Abs(a.shape.angle-b.shape.angle)<=.0001f&&
                Mathf.Abs(Quaternion.Dot(a.shape.rotation,b.shape.rotation))>=.99999f&&
                (!a.hasContact||(a.point-b.point).sqrMagnitude<=.0001f)&&a.historical==b.historical&&(!a.historical||Math.Abs(a.historyTick-b
                    .historyTick)<=.02);
        }
        static void Store(CombatTraceRecord record)
        {
            for(int i=0;i<_count;i++)
            {
                int at=(_head-1-i+Capacity)%Capacity;
                if(Same(Ring[at],record))
                {
                    Ring[at]=record;
                    return;
                }
            }
            if(_count==Capacity)Dropped++;
            else _count++;
            Ring[_head]=record;
            _head=(_head+1)%Capacity;
        }
        static void Emit(CombatWorld world,CombatTraceRecord record)
        {
            var manager=world.predictionManager;
            if(!Enabled||!manager||manager.isCatchingUpFrames)return;
            if(!manager.isServer&&manager.isVerified)return; // A reconstructed verified client query is not a server trace.
            if(_tick!=manager.localTickInContext||_session!=manager.sessionSeed)
            {
                _tick=manager.localTickInContext;
                _session=manager.sessionSeed;
                _ordinalCount=0;
            }
            record.tick=_tick;
            record.session=_session;
            record.ordinal=NextOrdinal(record);
            record.server=manager.isServer;
            if(record.ordinal==0)return;
            Store(record);
            if(!record.server)return;
            if(_pendingCount==Capacity)
            {
                _pendingRead=(_pendingRead+1)%Capacity;
                _pendingCount--;
                Dropped++;
            }
            Pending[(_pendingRead+_pendingCount)%Capacity]=record;
            _pendingCount++;
        }
        public static void Record(CombatWorld world,ActorKey source,uint activation,AbilityId ability,CombatShape shape,CombatContact hit,CombatFailure failure,
            double history,AbilityDefinitionId definition=AbilityDefinitionId.None,uint pulse=0,byte emission=0,byte pass=0)
        {
            if(!Enabled)return;
            var record=new CombatTraceRecord {actor=source.id,life=source.life,
                activation=activation,ability=ability,definition=definition,pulse=pulse,emission=emission,pass=pass,shape=shape,failure=failure,
                    historyTick=history,historical=history>=0,
                hasContact=hit.collider,point=hit.point,normal=hit.normal,distance=hit.distance};
            if(hit.actor)
            {
                record.target=hit.actor.ObjectId;
                record.targetLife=hit.actor.State.life;
                if(hit.actor.hurtbox)
                {
                    if(history>=0)record.hasTargetShape=hit.actor.hurtbox.Historical(world.predictionManager,history,out record.targetShape,out record
                        .colliderTick);
                    else
                    {
                        record.targetShape=hit.actor.hurtbox.Shape;
                        record.hasTargetShape=true;
                    }
                }
            }
            Emit(world,record);
        }
        public static void Effect(CombatWorld world,in CombatHit hit,int damage)
        {
            if(!Enabled||!hit.target)return;
            Emit(world,new CombatTraceRecord {effect=true,actor=hit.sourceKey.id,life=hit.sourceKey.life,activation=hit.activation,
                ability=hit.ability,definition=hit.definition,pulse=hit.pulse,emission=hit.emission,pass=hit.pass,target=hit.targetKey.id,targetLife=hit
                    .targetKey.life,damage=damage,health=hit.target.State.health,shield=hit.target.State.shield,
                hasTargetShape=hit.target.hurtbox,targetShape=hit.target.hurtbox?hit.target.hurtbox.Shape:default});
        }
        public static void Flush()
        {
            if(_world&&_world.predictionManager)ResetForSession(_world.predictionManager.sessionSeed);
            if(!_network||!_network.isServer||_pendingCount==0||Time.unscaledTime<_nextSend)return;
            _nextSend=Time.unscaledTime+.02f;
            if(!_network.TryGetModule<PlayersManager>(out var players,true))return;
            var auth=_network.GetComponent<LocalLabAuthenticator>();
            if(!auth)return;
            var packet=new CombatTracePacket {count=(byte)Mathf.Min(2,_pendingCount),first=Pending[_pendingRead],dropped=Dropped};
            _pendingRead=(_pendingRead+1)%Capacity;
            _pendingCount--;
            if(packet.count>1)
            {
                packet.second=Pending[_pendingRead];
                _pendingRead=(_pendingRead+1)%Capacity;
                _pendingCount--;
            }
            foreach(var connection in auth.DiagnosticPeers)
                if(players.TryGetPlayer(connection,out var player))_network.Send(player,packet,Channel.Unreliable);
        }
    }
}
#endif
