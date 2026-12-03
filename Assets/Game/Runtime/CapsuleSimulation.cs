using Unity.Profiling;
using UnityEngine;
using CapsuleGame.Combat;

namespace CapsuleGame
{
    // One typed simulation path, shared by prediction and behavioral verification.
    public static class CapsuleSimulation
    {
        public const float ContactTolerance = ControllerContract.ContactTolerance, MaxSnapDistance = ControllerContract.MaxSnap;
        const float ProbeLift = ControllerContract.ProbeLift, ProbeRange = ControllerContract.ProbeRange;

        // Numeric thresholds of the motor. They are part of the simulation: change them only with a golden master update.
        const float MaxStepSeconds = .1f;
        const float ProbeInsetOfRadius = .25f;
        const float MinProbeRadius = .01f;
        const float SlideMinNormalY = .05f;
        const float WishEpsilonSqr = .0001f;
        const float ConstrainedFacingSqr = .5f;
        const float TangentEpsilonSqr = .000001f;
        const float DashRemainderEpsilon = .000001f;
        const float FacingEpsilonSqr = .01f;
        const float SnapMinNormalY = .1f;

        public struct Support
        {
            public bool found, walkable, contact;
            public Vector3 normal;
            public float separation;
        }
        // An action sequence is fresh when it is ahead of the last consumed one by at most MaxActionAdvance (uint wrap-around safe).
        public static bool IsFreshAction(uint sequence, uint consumed)
        {
            uint advance = unchecked(sequence - consumed);
            return advance != 0 && advance <= ControllerContract.MaxActionAdvance;
        }

        public static bool ConsumeAction(uint sequence, ref uint consumed)
        {
            if (!IsFreshAction(sequence, consumed)) return false;
            consumed = sequence;
            return true;
        }
        public static Support Probe(CharacterController capsule, int worldMask)
        {
            float radius = capsule.radius;
            float inset = Mathf.Min(capsule.skinWidth, radius * ProbeInsetOfRadius);
            float castRadius = Mathf.Max(MinProbeRadius, radius - inset);
            var bottom = capsule.transform.TransformPoint(capsule.center) - Vector3.up * (capsule.height * .5f - radius);
            bool found = Physics.SphereCast(bottom + Vector3.up * ProbeLift, castRadius, Vector3.down,
                out var hit, ProbeRange, worldMask, QueryTriggerInteraction.Ignore);
            if (!found) return default;
            float gap = Vector3.Dot(bottom - hit.point, hit.normal) - radius;
            return new Support { found = true, normal = hit.normal, separation = gap,
                walkable = hit.normal.y >= Mathf.Cos(capsule.slopeLimit * Mathf.Deg2Rad),
                contact = gap <= capsule.skinWidth + ContactTolerance };
        }
        public static Vector3 Surface(Vector3 velocity, Vector3 normal)
        {
            var tangent = Vector3.ProjectOnPlane(velocity, normal);
            return tangent.sqrMagnitude > TangentEpsilonSqr ? tangent.normalized * velocity.magnitude : Vector3.zero;
        }
        static readonly ProfilerMarker StepMarker = new ProfilerMarker("CapsuleSimulation.Step");
        public static void Step(CharacterController capsule, CapsuleMotor.MoveInput input,
            ref CapsuleMotor.MoveState s, float dt, int worldMask, MovementConstraint constraint = default)
        {
            using var stepScope = StepMarker.Auto();
            if (!float.IsFinite(dt) || dt <= 0 || dt > MaxStepSeconds) throw new System.ArgumentOutOfRangeException(nameof(dt));
            input = CapsuleMotor.Validate(input);
            ConsumeActions(input, ref s, constraint, out bool jump, out bool dash);
            ResolveContinuousInput(ref input, ref s, dt);
            TickTimers(ref s, jump, dt);

            bool wasGrounded = s.grounded;
            var support = Probe(capsule, worldMask);
            ApplySupport(ref s, support, dt);

            var wish = new Vector3(input.move.x, 0, input.move.y);
            // A combat constraint may own facing (skill aim); otherwise the walk direction does.
            if (constraint.enabled && constraint.facing.sqrMagnitude > ConstrainedFacingSqr) s.facing = constraint.facing.normalized;
            else if (wish.sqrMagnitude > WishEpsilonSqr && s.dashLeft <= 0) s.facing = wish.normalized;
            bool jumped = StartJumpOrDash(ref s, wish, jump, dash);

            var previous = capsule.transform.position;
            CollisionFlags flags = Locomote(capsule, input, ref s, support, wish, dt, constraint);
            if ((flags & CollisionFlags.Above) != 0 && s.vertical > 0) s.vertical = 0;
            SnapToGround(capsule, ref s, ref flags, worldMask, wasGrounded, jumped);

            s.velocity = (capsule.transform.position - previous) / dt;
            if (s.facing.sqrMagnitude > FacingEpsilonSqr) capsule.transform.rotation = Quaternion.LookRotation(s.facing, Vector3.up);
            RecoverFromFall(capsule, ref s);
        }

        // Jump and dash are edge-triggered by a sequence number; a combat action block cancels both.
        static void ConsumeActions(in CapsuleMotor.MoveInput input, ref CapsuleMotor.MoveState s, in MovementConstraint constraint,
            out bool jump, out bool dash)
        {
            jump = input.hasSample && ConsumeAction(input.jumpSequence, ref s.jumpConsumed);
            dash = input.hasSample && ConsumeAction(input.dashSequence, ref s.dashConsumed);
            if (constraint.enabled && constraint.blockActions)
            {
                jump = dash = false;
                s.jumpBuffer = 0;
                s.dashLeft = 0;
            }
        }

        static void TickTimers(ref CapsuleMotor.MoveState s, bool jump, float dt)
        {
            s.cooldown = Mathf.Max(0, s.cooldown - dt);
            s.jumpBuffer = jump ? ControllerContract.JumpBuffer : Mathf.Max(0, s.jumpBuffer - dt);
            s.detach = Mathf.Max(0, s.detach - dt);
        }

        static void ApplySupport(ref CapsuleMotor.MoveState s, in Support support, float dt)
        {
            s.grounded = support.walkable && support.contact && s.vertical <= 0 && s.detach <= 0;
            s.sliding = support.found && support.contact && support.normal.y > SlideMinNormalY && !support.walkable && s.vertical <= 0;
            s.coyote = s.grounded ? ControllerContract.Coyote : Mathf.Max(0, s.coyote - dt);
        }

        // Returns whether a jump started this tick.
        static bool StartJumpOrDash(ref CapsuleMotor.MoveState s, Vector3 wish, bool jump, bool dash)
        {
            bool jumped = s.jumpBuffer > 0 && s.coyote > 0 && s.detach <= 0;
            if (jumped)
            {
                s.vertical = Mathf.Sqrt(2 * CapsuleMotor.Gravity * CapsuleMotor.JumpHeight);
                s.jumpBuffer = s.coyote = s.dashLeft = 0;
                s.detach = ControllerContract.Detach;
                s.grounded = false;
                s.jumpActivations++;
            }
            else if (dash && s.grounded && s.cooldown <= 0 && s.dashLeft <= 0)
            {
                s.dashDirection = wish.sqrMagnitude > WishEpsilonSqr ? wish.normalized : s.facing;
                s.facing = s.dashDirection;
                s.dashLeft = CapsuleMotor.DashDuration;
                s.cooldown = CapsuleMotor.DashCooldown;
                s.dashActivations++;
            }
            if (!s.grounded) s.dashLeft = 0;
            return jumped;
        }

        // Grounded movement is purely tangential to the surface; airborne movement integrates gravity and slides off steep slopes.
        static CollisionFlags Locomote(CharacterController capsule, in CapsuleMotor.MoveInput input, ref CapsuleMotor.MoveState s,
            in Support support, Vector3 wish, float dt, in MovementConstraint constraint)
        {
            CollisionFlags flags = CollisionFlags.None;
            float dashDt = Mathf.Min(dt, s.dashLeft);
            s.dashLeft = Mathf.Max(0, s.dashLeft - dt);
            var ordinary = wish * (input.run ? CapsuleMotor.RunSpeed : CapsuleMotor.WalkSpeed);
            if (constraint.enabled) ordinary *= constraint.speedScale;
            if (s.grounded)
            {
                s.vertical = 0;
                if (dashDt > 0) flags |= capsule.Move(Surface(s.dashDirection * CapsuleMotor.DashSpeed, support.normal) * dashDt);
                if (dt - dashDt > DashRemainderEpsilon) flags |= capsule.Move(Surface(ordinary, support.normal) * (dt - dashDt));
                // Keep locomotion purely tangential. Attachment is a separate bounded
                // downward snap in SnapToGround, not a force blended into the desired velocity.
            }
            else
            {
                float previousVertical = s.vertical;
                s.vertical = Mathf.Max(-CapsuleMotor.MaxFallSpeed, s.vertical - CapsuleMotor.Gravity * dt);
                if (s.sliding)
                {
                    var outward = new Vector3(support.normal.x, 0, support.normal.z).normalized;
                    float intoSlope = Vector3.Dot(ordinary, outward);
                    if (intoSlope < 0) ordinary -= outward * intoSlope;
                    ordinary += Vector3.ProjectOnPlane(Vector3.down * ControllerContract.SlideSpeed, support.normal);
                }
                flags |= capsule.Move(ordinary * dt + Vector3.up * ((previousVertical + s.vertical) * .5f * dt));
            }
            if (constraint.enabled && constraint.external.sqrMagnitude > 0) flags |= capsule.Move(constraint.external * dt);
            if (constraint.enabled && constraint.skillDisplacement.sqrMagnitude > 0) flags |= capsule.Move(constraint.skillDisplacement);
            return flags;
        }

        // A capsule that was grounded and left the surface by a small gap is pulled back down.
        static void SnapToGround(CharacterController capsule, ref CapsuleMotor.MoveState s, ref CollisionFlags flags, int worldMask,
            bool wasGrounded, bool jumped)
        {
            var after = Probe(capsule, worldMask);
            if (wasGrounded && !jumped && s.detach <= 0 && s.vertical <= 0 && after.walkable && !after.contact)
            {
                float down = (after.separation - capsule.skinWidth) / Mathf.Max(after.normal.y, SnapMinNormalY);
                if (down > 0 && down <= MaxSnapDistance)
                {
                    flags |= capsule.Move(Vector3.down * down);
                    after = Probe(capsule, worldMask);
                }
            }
            s.grounded = after.walkable && after.contact && s.vertical <= 0 && s.detach <= 0;
            if (s.grounded) s.vertical = 0;
        }

        // Falling below the kill plane (or a non-finite position) returns the capsule to its spawn.
        static void RecoverFromFall(CharacterController capsule, ref CapsuleMotor.MoveState s)
        {
            if (capsule.transform.position.y >= ControllerContract.KillPlane && float.IsFinite(capsule.transform.position.sqrMagnitude)) return;
            capsule.enabled = false;
            capsule.transform.position = s.spawn;
            capsule.enabled = true;
            s.vertical = s.dashLeft = s.coyote = s.jumpBuffer = s.detach = 0;
            s.velocity = Vector3.zero;
            s.grounded = s.sliding = false;
            s.fallbackMove = Vector2.zero;
            s.fallbackRun = false;
            s.missingTime = ControllerContract.MissingGrace;
            // Admission history and active cooldown survive automatic fall recovery.
            s.recoverySequence++;
        }

        static void ResolveContinuousInput(ref CapsuleMotor.MoveInput input, ref CapsuleMotor.MoveState s, float dt)
        {
            if (input.hasSample)
            {
                s.missingTime = 0;
                s.fallbackMove = input.move;
                s.fallbackRun = input.run;
                return;
            }
            s.missingTime = Mathf.Min(ControllerContract.MissingGrace + dt, s.missingTime + dt);
            if (s.missingTime <= ControllerContract.MissingGrace)
            {
                input.move = s.fallbackMove;
                input.run = s.fallbackRun;
            }
            else
            {
                s.fallbackMove = Vector2.zero;
                s.fallbackRun = false;
            }
        }
    }
}
