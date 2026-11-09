# V0.2.0.7 input-delivery diagnosis

Date: 2026-11-08. Baseline: V0.2.0.6, Unity Version Control changeset 11 on `/main`.

**A client stall can make a newly generated attack use an overdue simulation tick. Its repeated copies can all arrive too late for the server input queue, before combat validation ever sees it.** This was reproduced twice with two clients. Separately, running many complete Unity clients on this PC creates significant CPU and RAM pressure. These are different findings with different remedies.

This is a diagnosis, not a gameplay fix, a production qualification, or a published V0.2.0.7 release. The shipping source, installed SDKs, tick rate, expiry rules and security checks remain unchanged. New diagnostic tools and this report are local, unpublished files.

## What was established

1. Two independent, otherwise quiet two-client experiments reproduced missing attacks after deliberate client main-thread pauses. Each experiment accepted its three no-stall controls and all five 25–125 ms cases. Each lost its four 150–350 ms cases. The threshold depends on scheduling and prediction lead; 150 ms is not a universal cutoff.
2. In those eight missing cases, exact command identities appeared in serialized client input. Matching RPC windows reached the server. Every matched command-bearing outer tick was already behind the server. The server returned before decoding those inputs because the windows contained no needed ticks. There were no corresponding decode, queue, consume, sanitizer or acceptance observations for these commands.
3. Therefore, those particular missing attacks were not rejected by mana, cooldown, equipment or modifier rules. Repeating the same old input window cannot make an expired simulation slot current again.
4. Fresh short burst runs at 8 and 16 clients accepted all generated attacks. A new 30-client attempt stopped at the RAM guard while starting client 25, before steady combat. It is incomplete, not a pass and not a new measured combat failure.
5. The older completed 30-client failures showed substantial local contention. This supports scheduling pressure as a trigger. It is not evidence that the PC is defective, or proof that every older missing request had the same precise path.

## How the timing failure works

The client predicts ahead of the server under normal conditions. Each combat command has a frozen life, sequence, aim and original tick. `CombatCommandDelivery` repeats that identity for a bounded period; it never refreshes its age. The server receives input for particular outer simulation ticks and consumes input when those ticks occur.

After a sufficiently long client pause, the server continues advancing. On resumption, client catch-up ticks can ask for new input while the prediction head is still behind. The controlled probe generated its fresh Press at this input-gathering boundary. All of its command-bearing copies could be exhausted before the client supplied a usable future server slot. Later reconciliation/head recovery cannot retroactively insert those commands into already simulated server ticks.

The relevant installed SDK order is NetworkManager tick handling at execution order -999, ordinary identity frame input at default order 0, and PredictionManager queued-frame processing at order 1000. This order matters because production `CombatInputCapture.Read` also calls `Capture` on its first read of a render frame. Source inspection establishes that relationship; the controlled probe used synthetic input, not a real mouse click. A rendered hardware-input reproduction remains a required fix-validation step.

The input transport intentionally uses redundant unreliable windows and skips windows with no new needed ticks. This matches [PurrDiction input handling](https://purrnet.dev/docs/client-side-prediction/input-handling). The diagnosis checked the installed PurrDiction 1.4.1 source as well as the documentation.

## Controlled results

Two actual clients and one dedicated server ran on loopback, with no configured latency, jitter or loss. Client1 alone paused in LateUpdate and generated one new Bolt Press after resumption. Client2 remained a connected neutral control. Each trial settled before the next request. Requested pauses were 0, 0, 25, 50, 75, 100, 125, 150, 200, 250, 350 and 0 ms.

| Requested stall | Accepted, experiment A | Accepted, experiment B | Best observed input-slot lead at receipt, A / B |
| --- | --- | --- | --- |
| 0 ms, first control | Yes | Yes | +1 / +1 ticks |
| 0 ms, second control | Yes | Yes | +1 / +1 ticks |
| 25 ms | Yes | Yes | +1 / +2 ticks |
| 50 ms | Yes | Yes | 0 / +1 ticks |
| 75 ms | Yes | Yes | +1 / +1 ticks |
| 100 ms | Yes | Yes | 0 / 0 ticks |
| 125 ms | Yes | Yes | 0 / 0 ticks |
| 150 ms | No | No | -2 / -2 ticks |
| 200 ms | No | No | -6 / -4 ticks |
| 250 ms | No | No | -7 / -7 ticks |
| 350 ms | No | No | -14 / -15 ticks |
| 0 ms, recovery control | Yes | Yes | +2 / +1 ticks |

Each failed command had 15 serialized observations, all matched to past-tick RPC receipts. Those are repeated serialized copies, not 15 distinct physical UDP packets. Across both experiments all eight missing identities had zero sanitizer receipts and zero combat rejections. Each accepted identity activated once.

Example: experiment A trial 8 captured actor 9, life 1, sequence 8 at original tick 1807. Its first observed RPC receipt was at server tick 1813. Even its best observed repeated outer tick was two ticks behind. No copy reached the gameplay sanitizer. Subsequent zero-stall trial 12 succeeded, establishing recovery of the unchanged path.

Experiment A: `24547a451ded4a75b06cfcf2be9a2d42`. Experiment B: `3fe074e1790747b18b8d4a514e9e324e`.

A preceding run, `e7783c22eff041e68dd42443def7e641`, is retained as **invalid setup**: client connection order reversed, so the hard-coded SDK trace owner did not correspond to client1. The runner now waits for owner 001 before launching client2; the analyzer rejects an ownership mismatch. Its results are not counted above.

## New matched population probes

These used the same diagnostic binaries, 15 FPS clients, burst mode, 45 seconds of steady combat, short population ramps, one job worker per process, and the existing 768 MiB physical-RAM safety floor. No security or acceptance gate was relaxed. They are short diagnostic comparisons, not release qualification.

| Clients | Result | Attacks accepted | Server mean tick rate | Server forward p99 | Peak observed Bolts |
| --- | --- | --- | --- | --- | --- |
| 8 | Existing short-run gates passed | 880 / 880 | 59.974 Hz | 2.044 ms | 34 |
| 16 | Existing short-run gates passed | 1,756 / 1,756 | 59.987 Hz | 3.513 ms | 66 |
| 30 requested | Incomplete: RAM floor during client25 startup | No steady combat measurement | Not measured | Not measured | Not measured |

Client1's native trace independently joined 110/110 accepted Press identities at each successful population. Other clients retain the ordinary request/sanitizer/acceptance journals; native SDK tracing was deliberately limited to owner 001 to bound overhead.

Same-host generator-emission-to-server-acceptance p95 was 95.576 ms at 8 clients and 97.544 ms at 16; p99 was 114.451 and 112.884 ms respectively. These are scheduling-inclusive synthetic intent measurements, not physical click-to-display latency or WAN one-way delay. The 15 FPS generator frame pacing contributes substantially.

Run IDs: 8 = `5113ee22ca6e426e9530cb193de66999`; 16 = `73b10bc0ba974ee68ce359daa853786b`; attempted 30 = `145db3b1b4a64744b89ef329950388a9`.

## What the older load evidence says about this PC

The following is read-only analysis of frozen V0.2.0.6 evidence. Aggregate CPU is an approximate sum of recorded process CPU deltas across each sampling batch, divided by the machine's 12 logical processors. It excludes unrelated applications.

| Prior burst workload | Approx. owned-process total CPU mean | Client1 frame interval mean / p99 | Client1 prediction work p99 | Client1 verified-phase wall-time fraction |
| --- | --- | --- | --- | --- |
| 16 clients, 15 FPS, 120 s | 15.7% | 66.78 / 68.30 ms | 10.15 ms | 4.1% |
| 30 clients, 30 FPS, 120 s | 83.8% | 97.68 / 346.69 ms | 339.26 ms | 45.5% |
| 30 clients, 15 FPS, 600 s | 81.1% | 78.86 / 210.66 ms | 197.40 ms | 25.6% |

The completed old 30-client burst runs accepted 7,193/10,182 and 36,332/38,541 requests respectively. All unaccepted identities in those runs were absent from their sanitizer journals; no per-command SDK pipeline trace existed then. Their measured frame stalls overlap the range that produced late-slot loss in the controlled experiments. That is consistent evidence, not a retrospective exact classification of every missing command.

Verified-frame processing was the largest measured prediction phase on client1 in the failing runs. However, these phase durations measure wall time and include OS preemption and waits. We cannot infer that all of this time was CPU instructions in one function. Physics and simulation both deserve profiling under representative distributed load. The number of verified frames processed per batch also increased: means 3.99, 5.72 and 4.55; maxima 6, 27 and 26.

Running thirty complete simulation clients plus a server on one PC is a demanding load-generator topology. RAM-floor stops are host capacity limits, not game crashes. A faster or distributed test setup helps measure capacity, but it does not repair the demonstrated client-stall delivery behavior.

The separate prior 16-client recovery failure also remains recorded: one Press reached gameplay with the server still on the old weapon after its preceding Equip was missing. It failed closed with `NotEquipped`. These new Bolt-only probes do not resolve or reclassify that equipment dependency.

## Validation and error status

- All 1,493 existing regression checks passed in the diagnostic workspace: motor 103, combat 101, training 41, shield 31, modifiers 304 and authority 913. These are project regression assertions, not proof of every possible hostile interaction.
- Both diagnostic smoke artifacts completed with matching source and configuration identities. No gameplay fix was compiled into them.
- Accepted command keys were checked for duplicate activation. New complete population runs also retained the existing damage, ownership, instance-bound, query-overflow and tick-budget gates.
- Controlled and population traces reported zero observer overflow, parse faults and SDK callback faults. No runtime `.error.txt` files occurred in these runs.
- Input-starvation warnings remain visible: two per controlled experiment, eight at population 8, sixteen at population 16, and twenty-five in the aborted population ramp. Their message type was the SDK's prediction-head jump warning. No warning was hidden or reclassified as a clean console pass.
- The first isolated build was rejected because Unity's first import changed a URP settings asset during the build. Its evidence remains under `first-import`. A subsequent warm build produced matching stable artifacts. The original project asset did not change.
- This work did not rerun a connected rendered Editor console qualification, physical-input latency test, arbitrary WAN test or long-duration 30-client release suite. Editors were stopped and closed for the headless work.

## Recommended correction path

1. Correct the boundary between fresh intent capture, prediction-head recovery and tick assignment. A fresh real-world action should not silently receive a past simulation slot just because it is sampled during catch-up. First implement and compare candidates in the isolated workspace. Prefer supported SDK hooks; retain a minimal SDK reproduction before proposing any package change.
2. Preserve immutable command identity and a real bounded input age. If capture and tick binding are separated, retain capture time as well: deferring tick assignment must not renew an old click indefinitely. Do not accept client-provided time as proof of freshness. The server must retain its own ownership, tick-window, ordering and gameplay legality checks.
3. Keep exactly-once activation checks across replay, resends, held Channel, Charge release, equipment changes and modifiers. A reliable RPC alone does not make an old action timely and must not create a second combat authority path. Any acknowledgement/retry design needs explicit rejection, expiry and deduplication semantics.
4. Validate real rendered hardware capture after stalls, then repeat the controlled sweep with dense boundary cases and varied pause placement, FPS and latency. Add checks for UI focus, weapon/modifier changes and life transitions during the pause. This diagnosis supplies a repeatable regression trigger; it does not validate a fix that has not been written.
5. Profile verified simulation, physics, replay and dynamic object work with one client on a separate machine from the server/load generators when resources permit. Compare wall time with CPU samples. Keep replay and physics correctness while reducing demonstrated duplicate work or unnecessary participation. PurrDiction's presentation/prediction policies require a separate accuracy review before changing them.
6. Rerun original security, expiry, duplicate, lifecycle and adverse-network suites; then rerun the full original load matrix. Keep the prior failures and the new incomplete 30-client attempt in the record. Publish the next version only with its actual scope and remaining limitations.

The server must continue to derive authoritative hits, costs, state transitions and damage from validated intent. The relevant boundaries are described in [PurrDiction's security model](https://purrnet.dev/docs/client-side-prediction/security). Increasing a client buffer or trusting a client timestamp is not an established secure solution to this diagnosis.

## Files, evidence and reproduction

Original project diagnostic tools: AgentTools/InputDiagnosis (historical path: `AgentTools/InputDiagnosis`). The original shipping runtime files involved are [CombatInputCapture.cs](../../../../Assets/Game/Runtime/Combat/CombatInputCapture.cs), [CombatCommandDelivery.cs](../../../../Assets/Game/Runtime/Combat/CombatCommandDelivery.cs), [CombatLoadScenario.cs](../../../../Assets/Game/Runtime/Combat/CombatLoadScenario.cs), [CapsuleMotor.cs](../../../../Assets/Game/Runtime/CapsuleMotor.cs) and [CapsuleSmokeAgent.cs](../../../../Assets/Game/Runtime/CapsuleSmokeAgent.cs). They were read, not edited in the shipping project.

| Tool | Purpose |
| --- | --- |
| `SetupInputDiagnosis.ps1` in AgentTools | Copy frozen source and installed packages into a separate diagnostic project |
| `InstallInputDiagnosisHooks.ps1` | Add conditional observers to the isolated embedded SDK; preserve native before/after hashes |
| `InstallInputDiagnosisGame.ps1` | Install isolated game observer, synthetic probe and batch build helper |
| `InputPipelineDiagnosticHooks.cs` | Observe native upload, RPC receipt, decoded inputs, queue presence, consumption and stale pruning |
| `InputPipelineTrace.cs` | Bounded in-memory records, common Windows QPC timestamps, pacing samples and controlled pause marker handling |
| `InputDiagnosisBuild.cs` | Run existing checks and build the two matching diagnostic smoke endpoints |
| `Invoke-ControlledInputProbe.ps1` / `AnalyzeControlledInput.ps1` | Run and join the two-client controlled trials; assert traced ownership |
| `Invoke-TracedCombatLoad.ps1` / `Invoke-TracedLoadSequence.ps1` | Original load harness with native tracing enabled; retain all existing gates and RAM floor |
| `AnalyzeTracedLoad.ps1` | Join client1's generated requests to native input stages and authoritative activation keys |
| `AnalyzeExistingLoadCost.ps1` | Read frozen prior process/phase evidence; write a separate cost summary |
| `VerifyDiagnosticProvenance.ps1` | Verify shipping source is unchanged, all 1,951 original installed SDK files match baseline, and diagnostic artifacts match their source |

The SDK hook stage 4 is **queue contents observed after processing**, not proof of a new insertion. A queued duplicate can generate another observation. Transport callbacks show an application send boundary, not a physical wire capture. RPC joins use first tick, count and shared QPC ordering; identical retransmissions have no injected packet nonce and cannot be distinguished as physical packets. The report counts observed command-bearing slots accordingly.

Diagnostic project: `C:\Users\PC\Documents\agents\PurrnetVerification\V0.2.0.7-input-diagnosis`. Raw results are under its `TestResults/InputDiagnosis` and `TestResults/CombatLoad` directories. Existing V0.2.0.6 results were read without modification.

Identity:

```text
Original shipping source: a7a6ee6dca8ec9f58fe7eec65a09ff9def98438e271ed4bb30d65c866c080879
Diagnostic source:        5a3497e8e4830ab85c4e103bb76cf23ce277851f38d1d6012476eca64d3da752
Configuration:            f0dc308708561e3c99853b06d5673bc9e341ea19e686240422a04fc861b862fe
Native SDK before:       0e761c58d0499208156fd36de7777a173035f8aff43e8e4520796e7e75341e60
Native SDK after hooks:  78bf4f565f0af3441401f5623f6910272e06d29bfc815e91466194d48aadfe65
Unity / SDKs:            6000.6.8f1 / PurrNet1.25.0 / PurrDiction1.4.1
Diagnostic binary tag:   release0.2.0.6, protocol8, smoke+diagnostic defines
```

The diagnostic source digest covers Assets, Scripts, ProjectSettings and package metadata; it does not cover embedded package contents. Separate full package inventories cover those. Apart from the conditional SDK observers, the isolated import rewrote three PurrDiction Editor icon `.meta` files and one PurrNet Editor icon `.meta` file. The final inventory records the exact differences. These files never changed in the shipping installation.

The [evidence archive](../../../Evidence/V0.2.0.7/input-diagnosis.zip) preserves the new controlled/population data, invalid-run explanation, test XML, build manifests and provenance. Its [identity file](../../../Evidence/V0.2.0.7/archive-identity.json) records SHA-256 and byte length. Raw Unity batch logs are excluded because they can contain licensing credentials. Evidence is preserved locally; no new Unity Version Control check-in was performed.

Reproduction, from the original project, with both Editors closed and the isolated artifacts already built:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\AgentTools\InputDiagnosis\Invoke-ControlledInputProbe.ps1
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\AgentTools\InputDiagnosis\AnalyzeControlledInput.ps1 -ReportRoot '<reported controlled run directory>'
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\AgentTools\InputDiagnosis\VerifyDiagnosticProvenance.ps1
```

Do not rerun the one-time hook installers against an already instrumented workspace. The setup and install scripts use exact source anchors and intentionally fail instead of patching twice.
