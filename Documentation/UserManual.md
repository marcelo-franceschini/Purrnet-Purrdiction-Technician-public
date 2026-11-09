# User manual — V0.2.0.7

This is the input-timing correction version of the capsule training lab. The [V0.2.0.6 manual](History/Releases/V0.2.0.6/UserManual.md) describes the unchanged controller, combat, UI, status, shield and damage systems in detail. This manual explains the new behavior and the version's validation limits.

## Playing

Use Unity6000.6.8f1. PurrNet remains1.25.0. PurrDiction is the installed1.4.1 source plus the local clock correction under Packages; keep that folder with the project. There is no new gameplay checkbox or animation dependency.

Open `Assets/Game/Scenes/ControllerLab.unity` in the original Editor and the existing ParrelSync clone. Author changes in the original. Packages are copied separately by ParrelSync: stop the clone and sync its Packages folder before reopening it after a package change. The original and clone must use protocol9 and the same configuration/content.

Start Play in the original first and wait for its pawn; then Play the clone. Focus the desired Game view. Stop the clone before the host. Each client owns a different pawn at the same shared spawn; players do not physically block one another.

WASD moves relative to the camera; Shift runs30% faster; Ctrl dashes at twice walking speed for0.15s with2s cooldown; Space jumps. Stairs use ramp colliders. Keys1–6, slots and wheel select the six skills; LMB uses the selected skill. Hold Channel/Charge and release Charge. RMB has no ability. The modifier row, health/mana/shield and dark-red dummy damage numbers work as before.

## What changed behind the scenes

The server always receives proposed input and computes legal outcomes. The client predicts responsiveness and reconciles against server state. During a long client frame, the installed network clock advances through elapsed ticks but runs only its normal-tick budget. Before this fix, a fresh click could be assigned to an overdue prediction slot and expire before combat validation ever saw it.

The input reader now avoids those overdue slots. After a budget-exceeding frame it captures after reconciliation. The local SDK patch also restores bounded prediction-head progress for skipped callbacks, so delayed feedback is not required to discover all missing clock progress. It does not create input for skipped ticks or advance server simulation.

This is clock/input scheduling. It is not an increase in movement speed, tick rate, damage, forgiveness windows or client authority. The simulation remains60Hz. An already captured combat command keeps the same sequence, life, aim and original tick; it cannot become fresh again through retries.

## Important code

| File/function | Responsibility |
| --- | --- |
| `CapsuleInputReader.Update` | Samples the native clock before NetworkManager catch-up and detects a frame that exceeds its normal-tick budget |
| `InputCaptureClock.ExceedsCatchUpBudget` | Uses the actual boundary, pacing interval and configured maximum rather than assuming every elapsed tick runs gameplay |
| `InputCaptureClock.IsLiveSlot` | Allows fresh sampling when the callback is current; invalid clocks fail closed |
| `CapsuleInputReader.Capture` | Captures hardware once per render frame, covering both frame and tick callers |
| `CapsuleInputReader.LateUpdate` | Captures after all Update reconciliation in recovery/new-ownership cases |
| `CombatInputCapture.Capture/Read` | Creates frozen combat commands / reads the existing sample and bounded delivery cache |
| `CombatCommandDelivery` | Repeats immutable command identities and prunes expired/wrong-life commands |
| SDK `RecoverSkippedInputClock` | Accounts for skipped callbacks, intentional pauses and existing head progress; caps recovery work |
| SDK `RememberInputClockFrame` | Stores the final head after reconciliation for the next frame's accounting |
| `CapsuleMotor.SanitizeInput/Simulate` | Existing server normalization and authoritative movement/combat execution |
| `InputTimingProbe` | Explicit smoke-build pause fixture; ordinary builds exclude it |
| `ControllerBuild` | Runs all checks, normalizes version settings and hashes source including embedded SDK contents |

Runtime files are under `Assets/Game/Runtime`; regression/build code is under `Assets/Game/Editor`; the patched SDK is under `Packages/dev.purrnet.purrdiction`. Maintained runners live under `Scripts/CI`. The [patch document](PurrDiction-Clock-PatchV0.2.0.7.md) explains the native integration points; use [GettingStarted](GettingStarted.md) for the Git repository setup.

## Validation and its meaning

The historical migration recorded1,766 passing regression assertions and43/43 controlled timing requests, including one-second client pauses and simulated latency/loss. Each recorded identity joined to server validation and activated once. The historical rendered before/after device-input comparison reproduced the old stall failure and passed with its clock correction. Lifecycle, hostile-client, six-skill and modifier suites were rerun then; the [validation report](Input-Fix-ValidationV0.2.0.7.md) records that evidence. Current readiness changes require their own qualification; see [implementation and current limits](ReadinessImplementation.md).

These tests establish the recorded scenarios. They do not prove every possible cheat, network condition, server overload, disconnect or arbitrarily long freeze. This remains a local training environment with public hosting/identity and production-scale qualification unfinished.

Earlier population attempts hit the RAM floor while background memory use was higher. A memory-floor stop is an incomplete test, not a pass. The floor remains768MiB physically available. Test profiles run sequentially with Editors closed and are retried only when resources permit. See the report for the population actually completed. Distributed clients or later cloud testing remain necessary for representative deployment qualification; no cloud resources were provisioned.

## Repeating the checks

Use the project verification script against an isolated source workspace. It runs the eight regression suites and builds smoke/ordinary client/server endpoints. Source drift during a build fails the artifact rather than qualifying it.

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\Scripts\CI\Invoke-ControllerVerification.ps1 -ProjectPath '<isolated project>'
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Scripts\CI\Invoke-InputTimingMatrix.ps1 -ProjectPath '<built project>' -Release 0.2.0.7 -ImpairedFirst
```

The timing runner requires explicit smoke artifacts; ordinary builds exclude its fixture. The other CI runners accept `-Release 0.2.0.7`. Load profiles retain their error, identity, exact-damage, instance-bound and RAM guards. Keep failures and partial runs with their actual status.

Native starvation warnings are retained as observations; they are not silently removed to make a test green. See the report for the startup/warm/Edit console phases and known compiler warnings.

## Choosing forward or backward

Move forward based on the exact validated profiles and acceptable gameplay feel. The targeted stall-delivery failure has direct before/after evidence. Broader capacity and public-service readiness remain separate decisions.

The local SDK patch needs maintenance during any PurrDiction upgrade. Its original locked Git revision, original/native hashes and exact delta are documented. Build identity now includes that source, so editing it invalidates the prior artifact identity.

For rollback in this Git project, use a coherent Git revision with its matching manifest/lock, embedded SDK and regenerated builds. V0.2.0.6 changeset11 belongs to the historical Unity Version Control workspace. Do not mix old/new peers or only delete the new partial file: the corresponding integration points and compatibility contract belong to the same version. Stop both Play sessions and close the affected Editors before switching revisions.

Saving files is local persistence. A Git commit records local history; an explicit push publishes it to the configured private GitHub repository. Check the actual history and verification receipt; saving or committing does not automatically publish or qualify a change.
