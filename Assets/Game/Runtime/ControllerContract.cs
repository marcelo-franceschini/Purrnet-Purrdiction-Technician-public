using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using PurrNet.Packing;
using UnityEngine;

namespace CapsuleGame
{
    // Immutable match configuration. Changing simulation/schema values requires compatibility review.
    public static class ControllerContract
    {
        // Protocol 13 is the first wire revision that carries both the input clock (PR 1) and the 26-ability
        // catalogue (upstream). Peers built from either lineage alone are refused at admission, by design.
        public const string Release = "0.2.7", Content = "ability-examples-26-v3-input-clock"; // x-release-please-version
        public const ushort Protocol = 13;
#if UNITY_EDITOR || CAPSULE_COMBAT_DIAGNOSTICS
        public const byte Diagnostics=1;
#else
        public const byte Diagnostics=0;
#endif
#if LAB_CAPACITY_100
        // Side task (December 1, 2026): capacity-ramp test variant only (Build/Linux/.../capacity).
        public const int TickRate = 60, MaxPlayers = 100, WorldMask = 1;
#else
        public const int TickRate = 60, MaxPlayers = 30, WorldMask = 1;
#endif
        public const float Walk = 5, Run = 6.5f, Dash = 10, DashDuration = .15f, DashCooldown = 2;
        public const float Gravity = 25, JumpHeight = 1.2f, MaxFallSpeed = 35;
        public const float JumpBuffer = .1f, Coyote = .1f, Detach = .12f, MissingGrace = .1f;
        public const float ContactTolerance = .008f, MaxSnap = .15f, ProbeLift = .08f, ProbeRange = .35f;
        public const float SlideSpeed = 5, KillPlane = -15;
        public const float Height = 2, Radius = .4f, Skin = .04f, SlopeLimit = 45;
        public const uint MaxActionAdvance = 1024;
        public static readonly Vector3 SharedSpawn=new Vector3(-4.5f,.08f,-12);
        public static string Fingerprint => ComputeFingerprint();

        static string ComputeFingerprint()
        {
            // Ordered, invariant round-trip representation; not process-dependent GetHashCode().
            float[] values = { Walk, Run, Dash, DashDuration, DashCooldown, Gravity, JumpHeight, MaxFallSpeed,
                JumpBuffer, Coyote, Detach, MissingGrace, ContactTolerance, MaxSnap, ProbeLift, ProbeRange,
                SlideSpeed, KillPlane, Height, Radius, Skin, SlopeLimit, SharedSpawn.x,SharedSpawn.y,SharedSpawn.z };
            var text = new StringBuilder(FormattableString
                .Invariant($"protocol={Protocol};tick={TickRate};players={MaxPlayers};mask={WorldMask};advance={MaxActionAdvance};") +
                "center=0,1,0;step=0;minMove=0;unitUpright=1;airRun=1;jumpWins=1;moveSchema=2;stateSchema=2;" +
                    "capture=lastLiveSlot-frameLatch-reconcileRecovery;clientClock=boundedSkippedTicks-v1;");
            foreach (float value in values) text.Append(value.ToString("R", CultureInfo.InvariantCulture)).Append(';');
            text.Append(CapsuleGame.Combat.CombatContract.Identity);
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString()))).Replace("-", "").ToLowerInvariant();
        }

        public static void ValidateCapsule(CharacterController cc, int worldMask)
        {
            if (!cc) throw new InvalidOperationException("CharacterController is required.");
            var t = cc.transform;
            for (var parent = t; parent; parent = parent.parent)
                if ((parent.localScale - Vector3.one).sqrMagnitude > .000001f)
                    throw new InvalidOperationException("Capsule and ancestors must have unit scale.");
            if (Vector3.Dot(t.up, Vector3.up) < .99999f ||
                Mathf.Abs(cc.height - Height) > .0001f || Mathf.Abs(cc.radius - Radius) > .0001f ||
                (cc.center - Vector3.up).sqrMagnitude > .000001f || Mathf.Abs(cc.skinWidth - Skin) > .0001f ||
                Mathf.Abs(cc.slopeLimit - SlopeLimit) > .0001f || cc.stepOffset != 0 || cc.minMoveDistance != 0)
                throw new InvalidOperationException("Capsule geometry must match the upright controller contract; steps are disabled.");
            int player = LayerMask.NameToLayer("Player");
            if (player < 0 || cc.gameObject.layer != player || worldMask != WorldMask || (worldMask & (1 << player)) != 0)
                throw new InvalidOperationException("Player layer and static-world support mask do not match the controller contract.");
        }
    }

    public enum LabDenial : byte { None, Protocol, Configuration, Content, LocalOnly, InvalidToken, ServerFull }

    public struct LabAdmission : IPackedAuto
    {
        public ushort protocol;
        public byte diagnostics;
        public string configuration, content, tokenProof;
        public static LabAdmission Current => new LabAdmission
        {
            protocol = ControllerContract.Protocol,
            configuration = ControllerContract.Fingerprint,
            content = ControllerContract.Content,
            diagnostics = ControllerContract.Diagnostics,
            tokenProof = string.Empty
        };
        public LabDenial Check()
        {
            if (protocol != ControllerContract.Protocol) return LabDenial.Protocol;
            if (!string.Equals(configuration, ControllerContract.Fingerprint, StringComparison.Ordinal)) return LabDenial.Configuration;
            return string.Equals(content, ControllerContract.Content, StringComparison.Ordinal) ? LabDenial.None : LabDenial.Content;
        }
    }
}
