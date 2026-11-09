# V0.2.0.4 — shield and damage-number qualification

Local Windows x64 Mono ControllerLab. User requested passive player shield30,5-second damage-free delay,6/s recharge, no RMB Shield, and dark-red numbers above damaged dummies. Baseline V0.2.0.3 / changeset8. UVCS history establishes the actual new checkpoint.

## Identity and implementation scope

- Source SHA256: d5901706c61f984f9556213d1d4da22512f11656e096d9539f22469d01724c36.
- Configuration: d6af832a379530dd51d23e1c36d213299f25521dc97707092717073b26f2e133.
- Release0.2.0.4; protocol5; content controller-passive-shield-5.
- Four matching completed Windows Mono smoke/release client/server manifests. Original source digest agrees. Scope remains all Assets/Scripts/ProjectSettings plus package manifest/lock. Unity6000.6.8f1, PurrNet1.25.0, PurrDiction1.4.1; no package upgrade.

Each player initializes with a separate full passive shield. Generic NPC initialization remains health-only; respawn preserves that policy. Positive absorbed/health damage restarts a300-tick delay plus the first10-tick refill interval. At60Hz this is a5-second wait, then1 point per1/6 second,6 per second, capped30. Typed rollback state owns the schedule. No wall-clock timer, new RPC, extra physics query or UI authority.

The removed active Shield has no descriptor, cooldown, acceptance tally, client request, button or RMB latch. Numeric ID7 remains reserved/rejected. The six authored attacks retain their descriptor values. Dummy numbers use acknowledged damageReceived deltas and a24-label local pool; they combine hits delivered together and seed first snapshots without historical popups. No speculative live health or sampled diagnostic feed drives them.

## Typed regression

Original and isolated workspace gates passed:

| Suite | Checks |
| --- | --- |
| Movement |103 |
| Combat |101 |
| Equipment/gesture |41 |
| Passive shield |31 |

Combat fixtures replace temporary Shield behavior with passive/retired-command assertions. Two obsolete right-gesture cases were removed from the previous43 equipment cases. Shield cases cover player/NPC initialization, absorption/overflow, exact delay and6/s rate, cap/no expiry/no cost, partial repair, health hits while empty, interruption, zero/negative/status-only effects, dead/respawn policy, missing owner input, value snapshots/replay and forged retired commands.

## Connected host and clone

The explicit server fixture applies damage to actual player combat state through CombatEffects.Apply. It is in AgentTools, outside player compilation; no shipped player damage endpoint was added.

- Both owners begin30. Host takes10 shield damage; remote takes40: remote shield0,health90.
- Remote takes another5 health damage after3 seconds. Its wait restarts.
- At fixture tick240,host shield20,remote0/health85. At420,host30,remote0. At545,remote6. At790,remote30/health85.
- A20-second clone watcher records replicated0 through30 and the shield vital; no Shield button. Health remains85, demonstrating recharge does not heal health.
- Full real-input UI probe passes selection without fire, captured drag, actual Bolt15, modal movement/action blocking, inert RMB with shield30, Charge-switch cancellation, one HUD and settled authoritative equipment/pose.
- Screenshot/DOM capture shows a15 above Near Target B with resolved dark-red RGBA(0.545,0.078,0.125,1), fixed pool24 and Shield30/30 beside health/mana. First no-hit capture had no active numbers. Players' fixture damage did not generate dummy numbers.

The training no-PvP rule is retained. These fixtures qualify authoritative shield behavior without changing the lab into a PvP game.

## Independent final artifacts

All runs below passed on the final source/configuration. Paths are under verification TestResults.

| Case | Run |
| --- | --- |
| Movement/shared spawn/unique ownership/admission rejection/disconnect-rejoin | Standalone/84cf7b2a9e354333b2185727ae7c0f92 |
| Six attacks, baseline | CombatStandalone/ddbe85c817314bec8203a9d150d7d9de |
| Six attacks, configured100ms latency/20ms jitter/3% loss | CombatStandalone/d2018fcae26c40c9830ed2e9e738c8a6 |

Both principal clients receive exactly one server acceptance for each of six attacks, actual damage/channel pulses, passive shield30 and settled poses. No query/effect budget overflow or runtime errors. Simulator flags apply at endpoints; they are not measured RTT. This is short integration, not a new sustained/WAN/capacity qualification. Historical V0.2.0.3 duration/load evidence remains explicitly historical.

## Release and retained evidence

Ordinary assembly inspection verifies required gameplay and the client damage-number class. Dedicated server omits that presentation class. Smoke injectors, phase fixtures, diagnostic trace/feed/renderer types and Unity.Pipeline.dll are absent from ordinary releases. Headless HUD bootstrap remains guarded by null graphics; no saved scene UIDocument.

Final D3D11 ordinary/mixed release captures were reviewed. Their completed review and source manifest snapshots are retained; details follow below.

## Failures and scope limits

- The first UI capture compiled a new eval during a short input edge and missed the Bolt. Capture now runs from a preinstalled observer. Another attempt captured the correct15 but lost application focus; it remains failed. A full subsequent probe passed.
- First isolated build was rejected by the source/settings drift guard after initial import. After batch exit the full source tree matched original again; the transient cause was not established. Added per-file before/after drift reports without weakening the guard. The warmed-workspace retry completed all four with matching final identity and passed post-build checks.
- Initial batch exit reported Unity JobTempAlloc shutdown warnings; the known Editor-only AppDomain assembly-enumeration warning remains. These are not evidence of a gameplay/HUD leak. No whole-game zero-allocation or leak-free claim is made.
- The popup pool is cosmetic/bounded and can replace old labels under heavy simultaneous damage. Snapshot aggregation is deliberate; this is not a full per-hit ledger. Numbers follow verified network state, including its delay.
- No public authentication/hosting, hostile transport, WAN fairness, other-platform/AOT, full-game performance or PvP qualification was added. No ten-minute query/capacity reruns were justified by this bounded resource/presentation change.

## Completion record

Final ordinary-0b51097dc7584b9992e1887438fde91c and mixed-3bf1137268de4ddebfcd7955e380abc9 captures passed review. Ordinary screenshot shows dark-red15 above Near Target A and Shield30/30 beside health/mana; verified target health85/70 follows Bolt/Ray. Shield button is absent. The mixed server records Bolt1/Ray1,2 casts,2 hits,30 damage,Shield30,0 rejections,equippedRay: right-click produced no third cast or Shield action. Client/server release logs contain no runtime exception or unsupported diagnostic packet.

Controlled [archive](Evidence/V0.2.0.4/qualification.zip): SHA2561c7745881415557a59bff2c130c1951b824ea8971ba6beab2e45f1199cf494d2;7,669,746 bytes;1066 final artifact hashes. [Receipt](Evidence/V0.2.0.4/qualification.json) and [index](Evidence/V0.2.0.4/README.md) retain exact scope. Binaries remain under C:/Users/PC/Documents/agents/PurrnetVerification/V0.2.0.4-passive-shield/Build/V0.2.0.4 outside source control.

Qualification/evidence is complete for the local scope. Both Editors are stopped. Reviewed pending-file hashes and qualified source/archive checks gate the authorized checkpoint. Actual changeset/final status comes from UVCS history and TestResults/ShieldV0.2.0.4/publication-receipt.txt, not a preassigned number.
