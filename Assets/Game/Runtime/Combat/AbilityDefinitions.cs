using System;
using System.Text;
using UnityEngine;

namespace CapsuleGame.Combat
{
    // Explicit content IDs. Family IDs and their shared cooldowns remain unchanged.
    public enum AbilityDefinitionId : byte
    {
        None = 0,
        ReferenceStrike = 1, ReferenceBolt = 2, ReferenceRay = 3,
        ReferenceGroundBox = 4, ReferenceChannel = 5, ReferenceCharge = 6,
        Slash = 16, Thrust = 17, HammerImpact = 18, ChargedSlash = 19,
        ArcaneBolt = 20, HeavyOrb = 21, ChargedOrb = 22, PrecisionRay = 23,
        TelegraphedRay = 24, SustainedBeam = 25, GroundEruption = 26, Blizzard = 27,
        PiercingBolt = 28, FanShot = 29, HomingOrb = 30, RicochetBolt = 31,
        ReturningBlade = 32, Grenade = 33, ChargedRay = 34, WeaponSpin = 35,
        ConeBreath = 36, ProximityTrap = 37, ExpandingRing = 38, SustainedBlizzard = 39,
        // 40 (Drain) and 41 (duplicate ArcSlash) are retired; do not reuse wire IDs.
        LungeThrust = 42, LimitedTurnBeam = 43
    }

    public enum AbilityDelivery : byte { Default, Projectile, Line, Area, Melee }
    public enum ProjectileMotion : byte { Straight, Homing, Ricochet, Returning, Ballistic }
    public enum AreaMode : byte { Burst, Periodic, Trap, Ring, Sustained }
    public enum ContactPolicy : byte { First, Pierce }

    public struct AbilityDefinition
    {
        public AbilityDefinitionId key;
        public string name;
        public AbilitySpec spec;
        public float forwardOffset, areaHeight;
        public int warningTicks;
        public bool charged, radial, persistent, announced;
        public AbilityDelivery delivery;
        public ProjectileMotion projectileMotion;
        public AreaMode areaMode;
        public ContactPolicy contacts;
        public int emissions, maxHoldTicks, projectileTicks;
        public float spreadDegrees, turnDegrees, coneDegrees, lungeDistance;
        public bool arc, thrust;
        public float sweepDegrees, followSpeed;
        public bool IsExample => (byte)key >= 16;
        public bool Allows(ModifierId modifier) => CombatContract.KnownModifier(modifier);
        public AbilityDelivery Delivery => delivery != AbilityDelivery.Default ? delivery :
            spec.id == AbilityId.Strike ? AbilityDelivery.Melee : spec.id == AbilityId.GroundBox ? AbilityDelivery.Area :
            spec.id == AbilityId.Bolt || spec.id == AbilityId.Charge ? AbilityDelivery.Projectile : AbilityDelivery.Line;
        public int EmissionCount => emissions > 0 ? emissions : 1;
        public int HoldLimit => maxHoldTicks > 0 ? maxHoldTicks : CombatContract.MaxHoldTicks;
        public int ProjectileLifetime => projectileTicks > 0 ? projectileTicks : spec.duration;
        public float TravelLimit => projectileMotion == ProjectileMotion.Ballistic ? spec.range * 2 + 2 : spec.range;
        public AreaMode Area => persistent && areaMode == AreaMode.Burst ? AreaMode.Periodic : areaMode;
        public bool Placement => Delivery == AbilityDelivery.Area || projectileMotion == ProjectileMotion.Ballistic;
    }

    // Value definitions are built once per installed match catalogue. Effects retain their key.
    public static class AbilityDefinitions
    {
        static readonly AbilityDefinitionId[] Examples =
        {
            AbilityDefinitionId.Slash, AbilityDefinitionId.Thrust, AbilityDefinitionId.HammerImpact,
            AbilityDefinitionId.ChargedSlash, AbilityDefinitionId.ArcaneBolt, AbilityDefinitionId.HeavyOrb,
            AbilityDefinitionId.ChargedOrb, AbilityDefinitionId.PrecisionRay, AbilityDefinitionId.TelegraphedRay,
            AbilityDefinitionId.SustainedBeam, AbilityDefinitionId.GroundEruption, AbilityDefinitionId.Blizzard,
            AbilityDefinitionId.PiercingBolt, AbilityDefinitionId.FanShot, AbilityDefinitionId.HomingOrb,
            AbilityDefinitionId.RicochetBolt, AbilityDefinitionId.ReturningBlade, AbilityDefinitionId.Grenade,
            AbilityDefinitionId.ChargedRay, AbilityDefinitionId.WeaponSpin, AbilityDefinitionId.ConeBreath,
            AbilityDefinitionId.ProximityTrap, AbilityDefinitionId.ExpandingRing, AbilityDefinitionId.SustainedBlizzard,
            AbilityDefinitionId.LungeThrust,
            AbilityDefinitionId.LimitedTurnBeam
        };
        static AbilityDefinition[] _definitions;
        static float[] _motion = {0,1};
        public static float MotionProgress(float progress)
        {
            float at=Mathf.Clamp01(progress)*(_motion.Length-1);
            int lower=Mathf.Min((int)at,_motion.Length-2);
            return Mathf.Lerp(_motion[lower],_motion[lower+1],at-lower);
        }
        public static bool ExamplesEnabled { get; private set; }
        public static int Count => ExamplesEnabled ? Examples.Length : 6;
        public static AbilityDefinitionId At(int index) => ExamplesEnabled ? Examples[index] : (AbilityDefinitionId)(index + 1);
        public static AbilityDefinitionId Cycle(AbilityId family, AbilityDefinitionId key, int step)
        {
            key = Canonical(family, key);
            int index = -1;
            for (int i = 0; i < Count; i++) if (At(i) == key)
            {
                index = i;
                break;
            }
            if (index < 0) return At(step < 0 ? Count - 1 : 0);
            return At((index + (step < 0 ? Count - 1 : 1)) % Count);
        }
        public static AbilityDefinitionId Canonical(AbilityId family, AbilityDefinitionId key) =>
            key == AbilityDefinitionId.None ? (AbilityDefinitionId)family : key;
        public static bool Known(AbilityId family, AbilityDefinitionId key)
        {
            key = Canonical(family, key);
            Ensure();
            return CombatContract.Primary(family) && (byte)key < _definitions.Length &&
                _definitions[(byte)key].spec.id == family && ((byte)key < 16 || ExamplesEnabled);
        }
        public static AbilityDefinition Get(AbilityId family, AbilityDefinitionId key = AbilityDefinitionId.None)
        {
            if (!Known(family, key)) throw new ArgumentOutOfRangeException(nameof(key));
            return _definitions[(byte)Canonical(family, key)];
        }
        public static AbilityDefinition Get(AbilityDefinitionId key)
        {
            Ensure();
            if ((byte)key >= _definitions.Length || _definitions[(byte)key].spec.id == AbilityId.None)
                throw new ArgumentOutOfRangeException(nameof(key));
            return _definitions[(byte)key];
        }
        static void Ensure()
        {
            if (_definitions == null) Install(CombatContract.Defaults(), false);
        }
        internal static void Install(AbilitySpec[] reference, bool examples, AbilityMotionProfile motion = null)
        {
            ExamplesEnabled = examples;
            if(motion)motion.Validate();
            _motion=motion?(float[])motion.progress.Clone():new float[]{0,1};
            _definitions = new AbilityDefinition[44];
            for (int i = 0; i < reference.Length; i++)
                Put(new AbilityDefinition { key = (AbilityDefinitionId)(i + 1), name = reference[i].id.ToString(),
                    spec = reference[i], forwardOffset = 1.2f, areaHeight = 2, charged = i == 5 });
            var slash = new AbilityDefinition { key = AbilityDefinitionId.Slash, name = "Arc slash",
                spec = AbilitySpec.Create(AbilityId.Strike,20,0,30,1.8f,.15f,windup:6,active:6,recovery:12),
                delivery = AbilityDelivery.Melee, arc = true, sweepDegrees = 140, areaHeight = 2 };
            Put(slash);
            var thrust = slash;
            thrust.key = AbilityDefinitionId.Thrust;
            thrust.name = "Spear thrust";
            thrust.spec.damage = 18;
            thrust.spec.windup = 8;
            thrust.spec.active = 4;
            thrust.spec.recovery = 14;
            thrust.spec.range = 3.2f;
            thrust.spec.radius = .18f;
            thrust.thrust = true;
            thrust.sweepDegrees = 0;
            Put(thrust);
            var hammer = slash;
            hammer.key = AbilityDefinitionId.HammerImpact;
            hammer.name = "Hammer impact";
            hammer.spec.damage = 35;
            hammer.spec.windup = 24;
            hammer.spec.active = 1;
            hammer.spec.recovery = 24;
            hammer.spec.cooldown = 72;
            hammer.spec.radius = 1.25f;
            hammer.radial = true;
            hammer.arc = false;
            hammer.forwardOffset = 1.2f;
            Put(hammer);
            var chargedSlash = slash;
            chargedSlash.key = AbilityDefinitionId.ChargedSlash;
            chargedSlash.name = "Charged slash";
            chargedSlash.charged = true;
            chargedSlash.spec.damage = 40;
            chargedSlash.spec.cooldown = 60;
            chargedSlash.spec.windup = 6;
            chargedSlash.spec.recovery = 24;
            Put(chargedSlash);
            var bolt = Get(AbilityDefinitionId.ReferenceBolt);
            bolt.key = AbilityDefinitionId.ArcaneBolt;
            bolt.name = "Arcane dart";
            Put(bolt);
            var heavy = bolt;
            heavy.key = AbilityDefinitionId.HeavyOrb;
            heavy.name = "Heavy orb";
            heavy.spec.damage = 25;
            heavy.spec.cost = 10;
            heavy.spec.cooldown = 45;
            heavy.spec.recovery = 12;
            heavy.spec.range = 18;
            heavy.spec.speed = 10;
            heavy.spec.radius = .25f;
            heavy.spec.duration = 108;
            Put(heavy);
            var charge = Get(AbilityDefinitionId.ReferenceCharge);
            charge.key = AbilityDefinitionId.ChargedOrb;
            charge.name = "Charged orb";
            Put(charge);
            var ray = Get(AbilityDefinitionId.ReferenceRay);
            ray.key = AbilityDefinitionId.PrecisionRay;
            ray.name = "Precision ray";
            Put(ray);
            var announced = ray;
            announced.key = AbilityDefinitionId.TelegraphedRay;
            announced.name = "Telegraphed ray";
            announced.announced = true;
            announced.spec.damage = 35;
            announced.spec.cost = 15;
            announced.spec.cooldown = 90;
            announced.spec.windup = 24;
            announced.spec.recovery = 18;
            Put(announced);
            var beam = Get(AbilityDefinitionId.ReferenceChannel);
            beam.key = AbilityDefinitionId.SustainedBeam;
            beam.name = "Sustained beam";
            Put(beam);
            var eruption = Get(AbilityDefinitionId.ReferenceGroundBox);
            eruption.key = AbilityDefinitionId.GroundEruption;
            eruption.name = "Circular eruption";
            eruption.radial = true;
            eruption.spec.radius = 2;
            Put(eruption);
            var blizzard = eruption;
            blizzard.key = AbilityDefinitionId.Blizzard;
            blizzard.name = "Blizzard";
            blizzard.persistent = true;
            blizzard.warningTicks = 30;
            blizzard.spec.damage = 4;
            blizzard.spec.cost = 20;
            blizzard.spec.cooldown = 240;
            blizzard.spec.duration = 180;
            blizzard.spec.pulse = 30;
            Put(blizzard);
            InstallNext();
            ValidateInstalled();
        }
        static void InstallNext()
        {
            AbilityDefinition Make(AbilityDefinitionId key, string name, AbilitySpec spec, AbilityDelivery delivery) =>
                new AbilityDefinition { key = key, name = name, spec = spec, delivery = delivery,
                    areaHeight = 2, forwardOffset = 1.2f, contacts = ContactPolicy.Pierce };
            var bolt = Make(AbilityDefinitionId.PiercingBolt, "Piercing bolt", AbilitySpec.Create(AbilityId.Bolt,15,5,30,24,.15f,20,duration:72),AbilityDelivery
                .Projectile);
            Put(bolt);
            var fan = Make(AbilityDefinitionId.FanShot, "Fan shot", AbilitySpec.Create(AbilityId.Bolt,8,8,45,12,.1f,20,recovery:12,duration:36),AbilityDelivery
                .Projectile);
            fan.emissions = 3;
            fan.spreadDegrees = 10;
            Put(fan);
            var homing = Make(AbilityDefinitionId.HomingOrb, "Homing orb", AbilitySpec.Create(AbilityId.Bolt,18,8,45,18,.2f,12,duration:90),AbilityDelivery
                .Projectile);
            homing.projectileMotion = ProjectileMotion.Homing;
            homing.turnDegrees = 90;
            Put(homing);
            var ricochet = Make(AbilityDefinitionId.RicochetBolt, "Ricochet bolt", AbilitySpec.Create(AbilityId.Bolt,15,8,45,24,.15f,20,duration:72),
                AbilityDelivery.Projectile);
            ricochet.projectileMotion = ProjectileMotion.Ricochet;
            Put(ricochet);
            var returning = Make(AbilityDefinitionId.ReturningBlade, "Returning blade", AbilitySpec.Create(AbilityId.Bolt,10,8,60,24,.2f,16,duration:90),
                AbilityDelivery.Projectile);
            returning.projectileMotion = ProjectileMotion.Returning;
            Put(returning);
            var grenade = Make(AbilityDefinitionId.Grenade, "Grenade", AbilitySpec.Create(AbilityId.Bolt,25,15,90,12,.2f,20,recovery:12,duration:36),
                AbilityDelivery.Projectile);
            grenade.projectileMotion = ProjectileMotion.Ballistic;
            Put(grenade);
            var ray = Make(AbilityDefinitionId.ChargedRay, "Charged ray", AbilitySpec.Create(AbilityId.Ray,40,15,90,20,windup:6,recovery:18),AbilityDelivery
                .Line);
            ray.charged = ray.announced = true;
            Put(ray);
            var spin = Make(AbilityDefinitionId.WeaponSpin, "Weapon spin", AbilitySpec.Create(AbilityId.Strike,22,0,60,2,.15f,windup:12,active:12,recovery:18),
                AbilityDelivery.Melee);
            spin.arc = true;
            spin.sweepDegrees = 360;
            spin.forwardOffset = 0;
            Put(spin);
            var cone = Make(AbilityDefinitionId.ConeBreath, "Cone breath", AbilitySpec.Create(AbilityId.Channel,3,2,45,6,.18f,15,duration:120,pulse:18),
                AbilityDelivery.Projectile);
            cone.coneDegrees = 70;
            cone.emissions = 3;
            cone.spreadDegrees = 35;
            cone.projectileTicks = 24;
            cone.contacts = ContactPolicy.First;
            Put(cone);
            var trap = Make(AbilityDefinitionId.ProximityTrap, "Proximity trap", AbilitySpec.Create(AbilityId.GroundBox,25,15,180,12,radius:2,windup:12,
                recovery:0,duration:300,pulse:6),AbilityDelivery.Area);
            trap.radial = true;
            trap.areaMode = AreaMode.Trap;
            trap.warningTicks = 30;
            Put(trap);
            var ring = Make(AbilityDefinitionId.ExpandingRing, "Expanding ring", AbilitySpec.Create(AbilityId.GroundBox,20,12,120,8,radius:4,windup:12,recovery:
                0,duration:30),AbilityDelivery.Area);
            ring.radial = true;
            ring.areaMode = AreaMode.Ring;
            ring.warningTicks = 18;
            Put(ring);
            var sustain = Make(AbilityDefinitionId.SustainedBlizzard, "Sustained blizzard", AbilitySpec.Create(AbilityId.Channel,4,3,240,12,radius:2,windup:12,
                duration:180,pulse:30),AbilityDelivery.Area);
            sustain.radial = true;
            sustain.areaMode = AreaMode.Sustained;
            sustain.warningTicks = 30;
            sustain.maxHoldTicks = 240;
            sustain.followSpeed = 3;
            Put(sustain);
            var lunge = Get(AbilityDefinitionId.Thrust);
            lunge.key = AbilityDefinitionId.LungeThrust;
            lunge.name = "Lunge thrust";
            lunge.spec.damage = 20;
            lunge.spec.windup = 12;
            lunge.spec.active = 6;
            lunge.spec.recovery = 18;
            lunge.spec.cooldown = 60;
            lunge.lungeDistance = 1.2f;
            Put(lunge);
            var beam = Make(AbilityDefinitionId.LimitedTurnBeam, "Limited turn beam", AbilitySpec.Create(AbilityId.Channel,3,1,45,12,.15f,duration:120,pulse:6),
                AbilityDelivery.Line);
            beam.turnDegrees = 90;
            Put(beam);
        }
        static void ValidateInstalled()
        {
            foreach (var d in _definitions)
            {
                if (d.key == AbilityDefinitionId.None) continue;
                var a = d.spec;
                if (!CombatContract.Primary(a.id) || a.damage < 0 || a.cost < 0 || a.cost > CombatContract.Mana ||
                    a.cooldown < 1 || d.EmissionCount > CombatContract.MaxBoltsPerActor || d.HoldLimit > 600 ||
                    !float.IsFinite(d.turnDegrees) || d.turnDegrees < 0 || !float.IsFinite(d.coneDegrees) || d.coneDegrees < 0 || d.coneDegrees > 180 ||
                    d.Delivery == AbilityDelivery.Projectile && (!float.IsFinite(a.speed) || !float.IsFinite(a.radius) || !float.IsFinite(a.range) || a
                        .speed <= 0 || a.radius <= 0 || a.range <= 0 || d.ProjectileLifetime <= 0 || d.ProjectileLifetime > 600) ||
                    a.id == AbilityId.Channel && (a.pulse <= 0 || a.duration <= 0) ||
                    d.arc && (a.active <= 0 || a.range <= 0 || a.radius <= 0 || !float.IsFinite(d.sweepDegrees) || d.sweepDegrees < 0 || d
                        .sweepDegrees > 360) ||
                    !float.IsFinite(d.followSpeed) || d.followSpeed < 0)
                    throw new InvalidOperationException($"Invalid ability example {d.key}.");
            }
        }
        static void Put(AbilityDefinition definition) => _definitions[(byte)definition.key] = definition;
        public static void AppendIdentity(StringBuilder text)
        {
            Ensure();
            text
                .Append($"definitions-v1:{ExamplesEnabled};radial=capsuleProjection+height;areas=sourceLifeAlive;blizzard=one-reserved-six-endInclusive;announced=lockedOrigin-live;modifiers=explicit;cooldowns=family;");
            foreach(float sample in _motion)text.Append(FormattableString.Invariant($"motion:{sample:R};"));
            foreach (var d in _definitions)
            {
                if (d.key == AbilityDefinitionId.None || d.IsExample && !ExamplesEnabled) continue;
                var a = d.spec;
                text.Append(FormattableString
                    .Invariant($"{(byte)d.key}:{(byte)a.id}:{a.damage}:{a.cost}:{a.cooldown}:{a.windup}:{a.active}:{a.recovery}:{a.duration}:{a.pulse}:{a.range:R}:{a.radius:R}:{a.speed:R}:{a.halfExtents.x:R},{a.halfExtents.y:R},{a.halfExtents.z:R}:{d.forwardOffset:R}:{d.areaHeight:R}:{d.warningTicks}:{d.charged}:{d.radial}:{d.persistent}:{d.announced};"));
                for (int i = 0; i < CombatContract.ModifierCount; i++) text.Append(d.Allows((ModifierId)i) ? '1' : '0');
                text.Append(FormattableString
                    .Invariant($":{d.Delivery}:{d.projectileMotion}:{d.Area}:{d.contacts}:{d.EmissionCount}:{d.HoldLimit}:{d.spreadDegrees:R}:{d.turnDegrees:R}:{d.coneDegrees:R}:{d.lungeDistance:R}:{d.arc};"));
                text.Append(FormattableString
                    .Invariant($"weaponSweep:{d.thrust}:{d.sweepDegrees:R};flight:{d.ProjectileLifetime}:{d.TravelLimit:R};follow:{d.followSpeed:R};"));
            }
        }
        public static CombatShape AreaShape(in AbilityDefinition definition, Vector3 ground) => definition.radial
            ? CombatShape.Cylinder(ground + Vector3.up * (definition.areaHeight * .5f), definition.spec.radius, definition.areaHeight)
            : CombatShape.Box(ground + Vector3.up, definition.spec.halfExtents, Quaternion.identity);
        public static AbilityDefinition AreaDefinition(AbilityDefinitionId key) => key == AbilityDefinitionId.None
            ? Get(AbilityId.GroundBox) : Get(key);
        public static CombatShape WeaponShape(in AbilityDefinition d, Vector3 origin, Vector3 direction, float progress)
        {
            direction.y = 0;
            direction = direction.sqrMagnitude > .0001f ? direction.normalized : Vector3.forward;
            progress = Mathf.Clamp01(progress);
            float reach = d.thrust ? Mathf.Lerp(.35f, 1, Mathf.Sin(progress * Mathf.PI)) : 1;
            var facing = Quaternion.AngleAxis(Mathf.Lerp(-d.sweepDegrees * .5f, d.sweepDegrees * .5f, progress), Vector3.up) * direction;
            return CombatShape.Capsule(origin, origin + facing * (d.spec.range * reach), d.spec.radius);
        }
    }
}
