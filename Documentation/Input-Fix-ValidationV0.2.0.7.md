# V0.2.0.7 validation and limits

Status: **targeted input timing fix validated; development release, NOT fully qualified for thirty clients.**

Source: `cda64c8639a5da43740b853eefac79457b7ab1feab15e64fae91a1d814481136`
Configuration: `6aad28bc4096f5db75ca2ad74bfca00189e642740b515bd1c41510bb591e62ba`

## Completed checks

All 1766 project regression assertions passed. Four smoke/ordinary client/server artifacts share the current source identity, including embedded SDK source. Ordinary DLL inspection found no smoke fixtures, native SDK observer hooks or runtime Pipeline endpoint. Clock recovery methods are private local callbacks.

| Suite | Assertions |
| --- | --- |
| motor | 103 |
| combat | 101 |
| training | 41 |
| shield | 31 |
| modifier | 304 |
| authority | 913 |
| input-timing | 173 |
| input-clock-sdk | 100 |

Final functional tests:

- PASS final-production-timing43
- PASS lifecycle-admission
- PASS hostile-input-ownership-replay-and-LAN-denial
- PASS six-skills-baseline
- PASS six-skills-impaired
- PASS modifier-matrix-baseline
- PASS modifier-matrix-impaired

The final clean timing sweep accepted43/43 exact request identities across15/30/60FPS, up to1s client pauses and configured latency80/jitter20/loss2. Native tracing was absent in these final artifacts; request keys joined to server ingress and authoritative acceptance, with duplicate keys rejected by the analyzer. Client clock recovery counters were observed; corresponding server counters stayed zero.

The rendered before/after comparison used equivalent test observers with the old controller and the revised candidate. Both no-stall controls passed; the old controller lost all three150/350/750ms-pause clicks, while the candidate accepted all five. Jump/Dash each activated once. Those are OS-injected device events through production capture, not physical-human click-to-display measurements. The final source additionally initializes newly owned readers conservatively and was independently rerun through the clean43-case timing and lifecycle suites.

## Load results

| Run | Clients | Profile | Seconds | Result | Accepted / requested | Server Hz | Forward p99 ms | Action p95 ms |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 7abd57ce7612451e83a7060e81b35e84 | 16 | mixed baseline | 120 | PASS:lossless | 621 / 621 | 60.008747431047745 | 1.5422108254079407 | 112.5545 |
| 7edbb757bf2148428ba1532167be470d | 16 | mixed baseline | 120 | INCOMPLETE: RAM floor | not measured |  |  |  |
| 84b5ea925f97458290fb4a5c799ae562 | 8 | mixed baseline | 120 | PASS:lossless | 313 / 313 | 60.000527740138651 | 0.7879904225539432 | 112.6734 |
| 85cfc7f7c2174369a8902e6be9faedb0 | 16 | burst impaired | 120 | PASS:lossless | 4189 / 4189 | 59.995449663194407 | 3.151961690215773 | 215.6773 |
| c8d62b69bf4846a5ba5a1b08246e672d | 8 | burst impaired | 120 | PASS:lossless | 2096 / 2096 | 60.001951183518393 | 1.241857812073484 | 215.4323 |
| d42d9b656a3d4bebbcb9d7b4576a5927 | 8 | burst baseline | 120 | PASS:lossless | 2089 / 2089 | 59.9991898827726 | 2.0885475648548275 | 113.8645 |
| ea5a96f56b034a47a3e35498e096b6b3 | 30 | burst baseline | 120 | PASS existing99% gate;delivery misses remain | 7866 / 7876 | 60.004099860563542 | 8.91509394076714 | 116.3392 |

Application-emission-to-server-acceptance latency includes colocated scheduling and the15FPS generators. It is not a measured WAN one-way delay, packet delivery ratio or physical-input latency. Forward percentiles use the existing logarithmic histogram upper bounds. RAM-floor stops retain their actual incomplete status. Profiles ran sequentially with Editors closed; the768MiB floor was not reduced.

The short30-player burst completed at60.004Hz with111 peak observed Bolts,3,379.7MiB minimum free RAM and8.915ms server forward p99. It accepted7,866/7,876 attacks(99.873%); ten identities were absent from the sanitizer and had no gameplay rejection. The unchanged99% runner gate passed, but this is not lossless qualification. This final build has no per-player native input-window observer, so the exact stage of those remaining misses is unresolved. The demonstrated controlled pause failure is corrected; remaining30-player delivery reliability and longer/mixed/impaired30-player profiles remain open.

## ParrelSync and console

Packages were synced from the original to the stopped sibling clone through ParrelSync. Both Editors then formed a fresh connected host/client session with two distinct pawns and one owned pawn each. Startup entries were retained separately; the warm60-second observation and final Edit Mode were required to contain no errors or warnings. See the console gate receipt for exact startup warning counts and its run directory.

## Retained failures and remaining work

- The application-only candidate failed the impaired stall profile and was rejected. The revised SDK+capture correction passed; the failed evidence remains.
- Two initial rendered fixture attempts were invalid due to viewport/focus and injection timing. They are not gameplay verdicts. Invalid screenshots are excluded from the evidence archive.
- The first final build stopped because the application release label was still0.2.0.6. Version normalization now precedes validation; all checks/builds were rerun.
- Existing upstream SDK redundant-new-keyword compiler warnings were not hidden or treated as gameplay errors. Console runtime/warm phases are evaluated separately.
- Thirty-client qualification, distributed/WAN tests, public identity/hosting, server-overload behavior and arbitrarily long stalls remain outside the demonstrated qualification. No cloud resource was provisioned.
- The prior V0.2.0.6 equipment-loss recovery result remains historical evidence; passing these profiles does not retrospectively reclassify it.

The embedded patch changes two runtime source files plus the new metadata file. It leaves server outcome validation and packet/gameplay expiry rules intact. See [patch maintenance](PurrDiction-Clock-PatchV0.2.0.7.md), the [changelog](History/Releases/V0.2.0.7/changelog.md) and [manual](UserManual.md).

## Evidence

Raw final receipts are under `TestResults/InputFix`, with referenced standalone/combat/load directories. The versioned [evidence index](Evidence/V0.2.0.7/README.md) points to the diagnosis archive and the new validation archive. The archive identity and entry hashes establish its contents. Repository history establishes publication; writing this report does not create a Unity Version Control changeset.
