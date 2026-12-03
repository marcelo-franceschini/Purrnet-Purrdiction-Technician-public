using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using PurrNet.Packing;
using UnityEngine;

namespace CapsuleGame.Combat
{
    // ID7 is retired; never recycle an on-wire ability ID.
    public enum AbilityId : byte { None, Strike, Bolt, Ray, GroundBox, Channel, Charge, Shield }
    public enum CastPhase : byte { Ready, Windup, Active, Recovery, Channel, Charging }
    public enum ModifierId : byte { None, Slow, Stun, Silence, DamageOverTime, Bind }
    public enum TriggerKind : byte { Press, Release, Equip, SetModifier }
    public enum CombatFailure : byte { None, Malformed, Sequence, Lifetime, Expired, Busy, Dead, Stunned, Cooldown, Resource, Aim, Placement, Capacity,
        QueryLimit, HistoryUnavailable, Cancelled, NotEquipped, Silenced }
    public enum ShapeKind : byte { Ray, Sphere, Capsule, Box, Cylinder, Cone, Ring }

    [Serializable]
    public struct AbilitySpec
    {
        public AbilityId id;
        public int damage, cost, cooldown, windup, active, recovery, duration, pulse;
        public float range, radius, speed;
        public Vector3 halfExtents;
        public static AbilitySpec Create(AbilityId id, int damage, int cost, int cooldown, float range=0,
            float radius=0, float speed=0, int windup=0, int active=0, int recovery=6, int duration=0, int pulse=0)
            => new AbilitySpec { id=id, damage=damage, cost=cost, cooldown=cooldown, range=range,
                radius=radius, speed=speed, windup=windup, active=active, recovery=recovery, duration=duration, pulse=pulse };
    }

    public static class CombatContract
    {
        public const int Health=100, Mana=100, Shield=30, RegenTicks=6, HoldGrace=6, BufferTicks=6;
        public const int ShieldDelayTicks=5*ControllerContract.TickRate, ShieldPointTicks=ControllerContract.TickRate/6;
        public const int SlowTicks=180, StunTicks=60, SilenceTicks=120, DotTicks=180, DotInterval=60, DotDamage=2;
        public const int BindTicks=120, ModifierCount=6;
        public static bool KnownModifier(ModifierId id)=>(byte)id<ModifierCount;
        public static bool Spell(AbilityId id)=>Primary(id)&&id!=AbilityId.Strike;
#if LAB_CAPACITY_100
        // Side task (December 1, 2026): room for 100 players + server bots + authored targets.
        public const int MaxActors=224, MaxCommands=4, MaxBoltsPerActor=8, MaxAreasPerActor=4;
#else
        public const int MaxActors=64, MaxCommands=4, MaxBoltsPerActor=8, MaxAreasPerActor=4;
#endif
        public const int MaxBolts=256, MaxAreas=128, MaxVictims=16, QueryCapacity=256, QueryBudget=1024, HitBudget=2048;
        public const int RespawnTicks=120, MaxChargeTicks=60, MinChargeTicks=12, MaxHoldTicks=120;
        public const float HurtHeight=2, HurtRadius=.4f, KnockSpeed=6, KnockDecay=18, MaxCoordinate=4096;
        public const float HistorySeconds=.5f,MaxRewindSeconds=.15f;
        public const bool ForwardViewOffsets=true;
        public const int HurtboxLayer=9;
        public const string Semantics="combat=6;equipment=ordered6-defaultBolt-preserveRespawn;switch=clearUnexecuted-cancelHeld-preserveRecovery;" +
            "training=noPlayerContacts;spawn=shared1;input=frozen4-repeat6;tally=6;buffer=newest6-phaseOrNearCooldown;phases=instigatorSpawn-lateBatch1;" +
            "ray=commandHistory-totalCap-currentEligibility;historyCandidate=1;shapeFixed=1;hurtLayer=9;projectile=liveSweep;trades=1;cost=noRefund;" +
            "effects=nextMove;life=1;queryOverflow=stop;";
        static AbilitySpec[] _specs=Defaults();
        public static AbilitySpec Get(AbilityId id) => _specs[(int)id-1];
        public static bool Known(AbilityId id) => Primary(id);
        public static bool Primary(AbilityId id) => id>=AbilityId.Strike&&id<=AbilityId.Charge;
        public static bool CanTarget(CombatActor source,CombatActor target)=>!source||!target||!source.IsPlayer||!target.IsPlayer;
        public static AbilitySpec[] Defaults()
        {
            var strike=AbilitySpec.Create(AbilityId.Strike,20,0,30,windup:6,active:6,recovery:12);
            strike.halfExtents=new Vector3(.9f,.8f,1.2f);
            var ground=AbilitySpec.Create(AbilityId.GroundBox,25,15,120,12,windup:12,recovery:0,duration:30);
            ground.halfExtents=new Vector3(2,1,2);
            return new[] { strike, AbilitySpec.Create(AbilityId.Bolt,15,5,18,24,.15f,20,duration:72),
                AbilitySpec.Create(AbilityId.Ray,15,8,30,20), ground,
                AbilitySpec.Create(AbilityId.Channel,3,1,30,12,.15f,duration:120,pulse:6),
                AbilitySpec.Create(AbilityId.Charge,40,10,45,24,.15f,20,duration:72) };
        }
        public static void Install(AbilityCatalogue catalogue)
        {
            if (!catalogue) throw new InvalidOperationException("Combat catalogue is required.");
            catalogue.Validate();
            if (Application.isPlaying && CombatWorld.Current && CombatWorld.Current.predictionManager &&
                CombatWorld.Current.predictionManager.networkManager &&
                (CombatWorld.Current.predictionManager.networkManager.isServer || CombatWorld.Current.predictionManager.networkManager.isClient))
                throw new InvalidOperationException("Cannot replace an active match catalogue.");
            _specs=(AbilitySpec[])catalogue.definitions.Clone();
            AbilityDefinitions.Install(_specs, catalogue.includeExamples, catalogue.lungeMotion);
        }
        public static void ResetDefaults()
        {
            _specs=Defaults();
            AbilityDefinitions.Install(_specs, false);
        }
        public static string Identity
        {
            get
            {
                var s=new StringBuilder(Semantics);
                s.Append(FormattableString
                    .Invariant($"modifiers=ordered-one-frozenPress;slow={SlowTicks};stun={StunTicks};silenceSpells={SilenceTicks};dot=singleRefresh-preserveNext:{DotTicks}:{DotInterval}:{DotDamage};delivery=keyedBatch-rollbackTickGate-terminalTransients;stunBuffer=clear-reject;overlapWorldPoint=boundsUnsupported-visibilityExact;"));
                s.Append(FormattableString
                    .Invariant($"shield=passivePlayers30;delay={ShieldDelayTicks};point={ShieldPointTicks};damageResets=1;respawnFull=1;"));
                s.Append(FormattableString
                    .Invariant($"bind=movementOnly:{BindTicks};projectiles=pulseIdentity-finiteLifetimeAndDistance;melee=sharedWeaponSweep;"));
                s.Append(FormattableString
                    .Invariant($"{Health};{Mana};{Shield};{RegenTicks};{HoldGrace};{BufferTicks};{MaxActors};{MaxCommands};{MaxBoltsPerActor};{MaxAreasPerActor};{MaxBolts};{MaxAreas};{MaxVictims};{QueryCapacity};{QueryBudget};{HitBudget};{RespawnTicks};{MaxChargeTicks};{MinChargeTicks};{MaxHoldTicks};{HurtHeight:R};{HurtRadius:R};{KnockSpeed:R};{KnockDecay:R};{HistorySeconds:R};{MaxRewindSeconds:R};{ForwardViewOffsets};"));
                foreach(var a in _specs)
                    s.Append(FormattableString
                        .Invariant($"{(int)a.id}:{a.damage}:{a.cost}:{a.cooldown}:{a.windup}:{a.active}:{a.recovery}:{a.duration}:{a.pulse}:{a.range:R}:{a.radius:R}:{a.speed:R}:{a.halfExtents.x:R},{a.halfExtents.y:R},{a.halfExtents.z:R};"));
                AbilityDefinitions.AppendIdentity(s);
                using var hash=SHA256.Create();
                return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(s.ToString()))).Replace("-","").ToLowerInvariant();
            }
        }
        public static bool Finite(Vector3 v) => float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z)&&Mathf.Abs(v.x)<=MaxCoordinate&&Mathf.Abs(v
            .y)<=MaxCoordinate&&Mathf.Abs(v.z)<=MaxCoordinate;
        public static int HurtLayer => LayerMask.NameToLayer("Hurtbox");
        public static int HitMask => ControllerContract.WorldMask | (HurtLayer<0?0:1<<HurtLayer);
    }
}
