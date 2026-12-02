# 0001: retain the reviewed PurrDiction clock patch

Status: accepted for gameplay baseline V0.2.0.7 and its Git migration.

The installed PurrDiction 1.4.1 source contains a bounded client prediction-clock correction required by the input-stall fix. It is therefore embedded at `Packages/dev.purrnet.purrdiction` and versioned with the project. PurrNet remains a Git dependency pinned to the resolved revision; the package lock is committed.

The recorded PurrDiction upstream baseline is `6b12714dc71beb2a87e7b752f17e728019b3610c`. The upstream `PredictionManager.cs` SHA-256 is `0e761c58d0499208156fd36de7777a173035f8aff43e8e4520796e7e75341e60`. Integration changes are in that file and `Runtime/Core/PredictionManager.InputClock.cs`; see [the patch explanation](../PurrDiction-Clock-PatchV0.2.0.7.md). The retained [upstream license](../ThirdParty/PurrDiction-LICENSE.txt) was retrieved from that exact revision.

The package is already patched. Do not rerun an old installer or replace the directory with upstream release contents without review. An upgrade must compare native tick budgets, lead/pause handling, checkpoint/reconciliation and input capture, then run timing, authority, release-exclusion and multiplayer gates. Remove the local correction only when the replacement behavior is understood and qualified.

This decision preserves the existing authority boundary. The client clock correction does not add damage authority or a new gameplay RPC. The eight SDK/application regression gates and ordinary assembly inspection remain part of the maintained verification workflow.

The approved readiness pass also removes the redundant `new` modifier from the `rigidbody` property declarations in `PredictedRigidbody.cs` and `PredictedRigidbody2D.cs` for Unity 6000.6.8f1. Names, property types and serialized fields are preserved. This is a documented local compile-warning correction, separate from the clock behavior; new build/multiplayer evidence is tracked in [ReadinessImplementation](../ReadinessImplementation.md).

Bounded input diagnostics for that investigation add `PredictionManager.InputDiagnostics.cs` and conditional call sites in `PredictionManager.cs`. The entire observer API and call sites are guarded by `CAPSULE_SMOKE_TESTS` or `CAPSULE_COMBAT_DIAGNOSTICS`; ordinary player assembly inspection must prove their absence. The observer receives read-only bit-span coordinates and never changes the wire format, input queue decisions, clock or application validity window. Collection requires an explicit local test flag and reports callback failures. Instrumented runs require measured overhead and complete owner/session coverage before their data support a causal conclusion.
