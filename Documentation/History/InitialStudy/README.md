# PurrNet / PurrDiction Technician

Study date: 2026-11-06. Status: implemented and tested through the v0.2.0 hardening pass. The original study below records the proposed design; current implementation details and measured results live in [the project README](../ProjectOverviewV0.2.0.7.md), [validation](../../Validation.md), and [security boundaries](../../Security.md).

## Purpose

Build, with the user's guidance, a minimal 3D top-down capsule controller with responsive multiplayer movement. Professional quality means explicit behavior, recoverable simulation state, measurable results, and a small maintainable implementation. It is an engineering target, not a claim that this unimplemented design is already production proven.

Research is restricted to https://purrnet.dev/docs and its child pages. No external tutorials, repositories, videos, or Unity documentation were used as research sources. Package URLs reproduced from the docs are installation coordinates, not researched external sources.

## Reading order

1. [Requirements and proposed defaults](01-Requirements.md)
2. [When to use PurrNet and PurrDiction](02-Networking-Decision.md)
3. [Packages, scenes, components, and assets](03-Component-Inventory.md)
4. [Input, state, replay, and presentation](04-Prediction-Contract.md)
5. [Movement, jump, run, and dash](05-Movement-Specification.md)
6. [Grounding, slopes, collision, and level geometry](06-Ground-Slopes-Collision.md)
7. [Automatic player spawning and lifecycle](07-Player-Spawning.md)
8. [Implementation and collaboration workflow](08-Professional-Workflow.md)
9. [Acceptance tests and diagnostics](09-Validation.md)
10. [Sources and documentation caveats](10-Sources.md)
11. [Decisions and questions for implementation](11-Decision-Log.md)
12. [Installed project and CLI/MCP inspection](12-Project-Audit.md)
13. [First playable milestone](13-Playable-Milestone.md)

## Evidence labels

- **Documented:** supported by the linked PurrNet documentation.
- **Proposed:** our project-specific engineering decision, subject to user guidance and testing. This is not a library guarantee.
- **Verify in project:** docs do not establish the exact behavior/API for the eventual installed version.

The numbered source ledger is the canonical record of what was learned. Other documents link directly to relevant pages and separate our design from those facts. A docs page labeled for a newer package does not prove that package is installed, released, or compatible with another selected version.

## Current recommendation

Use PurrNet as the networking foundation and PurrDiction for movement. Start with a CharacterController motor, PredictedTransform, and a small custom predicted input/state identity. Use one authoritative spawning path. Keep stairs visual only, with continuous ramp collision. See the decision document for alternatives and limits.

The project now runs in the original Editor and a ParrelSync clone. Current regression coverage is 75 checks, with live action-replay checks across packet blackouts. Earlier numbered study documents remain design/history references; use the project documentation above where implementation has superseded them.
