# Checkpoints

## V0.2.0.6 - Authority tests and measured load boundaries

Development checkpoint, **NOT fully qualified**. Adds30-player bounds, strict authority validation, bounded server cooldown-edge buffering, a concave overlap warning fix and1493 checks. Real hostile-client, functional, modifier, rendered UI/correction/lifecycle and16-client profiles passed;30-client pressure failed and other30-client profiles hit the host memory floor. Final Editors are clean in Edit Mode, with a retained clone startup pacing warning. See [qualification](Authority-QualificationV0.2.0.6.md), [measurements](Authority-MeasurementsV0.2.0.6.md), [manual](History/Releases/V0.2.0.6/UserManual.md), [changelog](History/Releases/V0.2.0.6/changelog.md) and [development evidence](Evidence/V0.2.0.6/README.md). Follows V0.2.0.5/cs10; UVCS history establishes the new changeset.

## V0.2.0.5 - Attack modifiers and delivery hardening

Preserves six equipped skills and panel dimensions, shrinks skill buttons and adds one selectable modifier: None, Slow50%/3s, Stun1s, Silence2s or DoT2/s for3 ticks. Ordered server selection freezes on press and travels with committed work. Effects refresh without stacking strength; DoT preserves one target cadence. Adds rollback tick/terminal guards and fixed hit-identity deduplication. Clears stunned buffers and preserves DoT's final refresh gap. Removes intrinsic Ray/Ground statuses.

103/101/41/31/304 regression gates; four matching Windows Mono artifacts; lifecycle/admission, ordinary six-skill and33-case/client modifier matrices in baseline/impaired profiles. Connected UI/queue/correction and release scope are recorded in the [qualification](Modifier-QualificationV0.2.0.5.md) and [evidence](Evidence/V0.2.0.5/README.md). See [manual](History/Releases/V0.2.0.5/UserManual.md) and [changelog](History/Releases/V0.2.0.5/changelog.md). Follows V0.2.0.4/cs9; actual publication number comes from UVCS history. Public production qualification remains separate.

## V0.2.0.4 - Passive shields and verified dummy damage numbers

Every player receives shield30 beside health/mana; damage drains it first,wait5 seconds without damage,then recharge6/s. Active/RMB Shield is removed and retired commands rejected. Dark-red numbers above dummies show verified actual damage with a fixed24-label pool. Six attack descriptors and training no-PvP remain.

Original/isolated103/101/41/31 gates,connected shield/HUD/RMB/number checks,four matching Windows Mono artifacts,short independent baseline/impaired integration and ordinary/mixed D3D11 release checks passed. See [manual](History/Releases/V0.2.0.4/UserManual.md),[changelog](History/Releases/V0.2.0.4/changelog.md),[qualification](Shield-QualificationV0.2.0.4.md) and [evidence](Evidence/V0.2.0.4/README.md). Follows V0.2.0.3/cs8; UVCS assigns actual publication number. Public production qualification remains separate.

## V0.2.0.3 - Equipped attacks and training HUD

2026-11-07. Six server-validated equipped attacks on LMB, separate RMB Shield, UI Toolkit weapon/vitals/target/help/inspector presentation, gesture/modal/focus capture, one shared training spawn with distinct ownership, and player-to-player attack pass-through. No package upgrade, animation, inventory persistence or PvP mode.

Fresh103 movement +101 combat +43 training/equipment/gesture and14 geometry/trace gates; connected UI/seven-skill/verified-target/correction checks; independent lifecycle/admission/skills, two600-second profiles and eight-client120-second exercise. Qualification distinguishes the sustained source from two final presentation fixes using complete source inventories and exact transformation checks. See [manual](History/Releases/V0.2.0.3/UserManual.md), [changelog](History/Releases/V0.2.0.3/changelog.md), [qualification](Training-QualificationV0.2.0.3.md) and [retained evidence](Evidence/V0.2.0.3/README.md).

Follows V0.2.0.2/changeset7. UVCS assigns the actual publication number; history/receipt establish check-in. This is a local Windows lab, not a public production deployment.

## V0.2.0.2 — Raw predicted combat

2026-11-07. Seven server-controlled predicted raw skills, fixed hurtboxes/native historical ray, resources/status/death/respawn, bounded query/instance work and accurate optional runtime query diagnostics. No animation or polished combat visuals. Existing camera-relative capsule movement and ramp stairs remain.

Final original/separate-workspace checks passed103 movement +101 combat cases and14 geometry/trace cases. Matching Windows x64 Mono smoke/release client/server artifacts passed the declared skill, admission/lifecycle, impairment, three600-second profile and eight-client120-second checks. D3D11 basic ordinary release and mixed diagnostic capability were reviewed; DX12 presentation is not qualified. See the [changelog](History/Releases/V0.2.0.2/changelog.md), [manual](History/Releases/V0.2.0.2/UserManual.md), [qualification](Combat-QualificationV0.2.0.2.md) and [retained evidence](Evidence/V0.2.0.2/README.md).

This follows V0.2.0.1/changeset6. The actual changeset containing this file is identified by UVCS history; no future number is preassigned. Public deployment/authentication, hostile transport, final game rules, other platforms and further performance/feel work remain separate decisions.

## V0.2.0.1 — Explicit input expiry and verified Windows builds

2026-11-06. Distinguish real input from missing samples, bound repeated ordinary movement, preserve genuine action-counter wrap without default-input actions, and honor Shift in the air. Centralize the immutable movement contract and add application compatibility with typed, built-player-tested denial reasons.

Validate the actual player/scene contract and fail builds on unsupported configuration. Expand the custom regression gate to 103 checks with reliable cleanup/fresh reports. Add authoritative evidence to keyboard probes and explicit Windows Mono client/dedicated-server builds plus a separate-workspace verification runner. Release-client assembly inspection confirms smoke automation is excluded.

See [the complete changelog](History/Releases/V0.2.0.1/changelog.md) for the file/function changes, evidence, reproduction commands, and remaining production boundaries. The actual UVCS changeset number is recorded by repository history when this checkpoint is published.

## v0.2.0 — Controller hardening

2026-11-06. Separate hardware input, authoritative simulation, pawn presentation, and session setup. Replace one-shot action booleans with consumed sequence IDs that remain safe when PurrDiction repeats exact input during starvation. Preserve cooldown/admission history during fall recovery, reset interpolation only from verified presentation state, and clear local ownership bindings on release.

Distinguish nearby surfaces from contact and remove speed-changing adhesion from slope movement. Use tangential movement and a separate bounded snap. Keep dash and ordinary partial-tick collision sweeps ordered. Add loopback-only player admission, cached diagnostic HUD/camera setup, corrected screen-space grid shadow coordinates, and guards around scene builders/migrations.

The regression gate now calls the typed kernel, throws on failure, and writes JUnit XML: 75/75 passed. Real ParrelSync keyboard jump and dash each activated once across a 2.4-second total packet blackout; server counts confirmed both. See Validation for scope and remaining production work. No public account service or whole-game performance certification is included.

## v0.1.2 — Camera-relative movement

2026-11-06. Map WASD to the camera's planar forward/right basis during local input collection; run and dash inherit the same movement direction. Preserve authoritative world-space input validation and avoid reading any camera during simulation/replay. Add mapping checks for all four keys at four headings and camera-diagonal normalization, bringing the motor suite to 37 passing checks. Update Editor keyboard probes for the new basis.

## v0.1.1 — Continuous ramp crests and ARPG camera

2026-11-06. Replace overlapping ramp/landing box colliders with continuous static meshes so the capsule can cross each crest. Add crest regressions: the previous geometry fails all three; corrected geometry passes 20/20 motor checks. No step-climbing workaround or movement-authority change.

Replace 38 thin grid-strip objects with an antialiased world-space grid shader. Add an inspector-configurable diagonal perspective follow camera (45-degree heading/elevation, 35-degree FOV). Keep WASD in the established world basis.

## v0.1.0 — First playable controller

2026-11-06. First playable capsule controller checkpoint in the existing Unity Version Control repository, on /main. The repository changeset history is the source of truth for successful publication and its changeset number.

Includes the ControllerLab scene, player prefab, materials, strict network configuration, package manifest/lockfile, ParrelSync integration, runtime movement, Editor verification helpers, and project documentation. Template tutorial assets and unused Unity AI packages were removed.

Movement is server-authoritative with client prediction: WASD walk, Shift run at +30%, Ctrl dash at twice walk speed with a two-second cooldown, Space jump, falling, ceilings, slopes, and ramp-backed stairs. Players spawn automatically and are removed on disconnect.

Validation before this checkpoint: 17/17 motor behavior checks passed. Real host and ParrelSync client keyboard input replicated with matching peer positions; disconnect/rejoin produced one fresh owned pawn. See [Validation](Validation.md) for measurements and [Security](Security.md) for current boundaries and production work remaining.

Generated caches, local Editor settings, logs, clone workspace, and TestResults captures are excluded. This is a source-control checkpoint, not a deployed public game or a production security sign-off.
