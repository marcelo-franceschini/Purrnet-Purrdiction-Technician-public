# Shared project instructions

## Recover the current task

- Work from this repository root. ParrelSync clones share assets and are not isolated editing worktrees.
- Start with `Documentation/AIWorkflow/CurrentTask.md`. Then read only the relevant parts of `Documentation/ProjectContext.md` and `Documentation/ValidationStatus.md`.
- `Documentation/AIWorkflow/OperatingGuide.md` describes roles, handoffs, limits, and recovery. Existing architecture decisions stay in `Documentation/Decisions/`.
- State the task, repository/branch, permitted changes, and historical validation identity before acting. A new chat does not inherit another provider's conversation.

## Authority and evidence

- The user requires a proposal before installations or changes. An explicitly approved scope remains authorized; do not ask again for the same work. Ask before expanding it.
- Current approval covers review and fixes of the local workflow files only. The demonstration authorizations (runs 01-03) are consumed; no model run is authorized. It excludes installations, global/profile settings, gameplay edits, Unity runs, commits/pushes, merge/deploy, account/license changes, and API billing.
- Use GitHub as `kenzorxuauj`. Unity must use the user's Google account `joaocolitti`; verify the correct Editor/project before controlling it. CLI login does not prove Hub licensing.
- Functional acceptance was recorded for the old candidate, but overall readiness is **INCOMPLETE**. The 30-client diagnostic has 87 missing legal actions and 98.834% CPU. Matrix and soak were not run. Do not turn these into PASS or rerun accepted campaigns without a justified, approved task.
- Historical validated source digest: `17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61`. Workflow changes under Scripts change the current digest. Preserve the old evidence under its original identity.

## Work and memory

- One architect leads a task. Flash receives bounded work. The other architect reviews substantial decisions or a specifically approved review. Do not create an automatic chain for every task.
- Use the installed official CLIs and their subscription logins. No token extraction, API fallback, provider/model fallback, quota resets/purchases, or automatic model retries. Keep prompts and outputs small.
- Use included subscription allowance only. Extra usage, credit overages and auto-reload must be disabled; wait for the allowance to reset. Normal architect defaults: GPT-6.1 Sol High and Claude Opus High. Worker default: Gemini Flash High. Extra High requires an explicit request; the old Codex migration chat was that exception. State and justify any task-specific effort change.
- Use `node Scripts/AIWorkflow/workflow.mjs status` to inspect the local run. It never calls a model. The runner only executes a prepared, explicitly authorized task once.
- The read-only runner passes an explicit, hashed context packet to workers and disables their file/command/web/MCP actions. Instructions are not an OS sandbox. It must stop on denied tools, invalid output, timeouts, cancellation, auth/quota errors, or changed input.
- Keep one writer per checkout and one Unity controller. Reviews are read-only. A completed model response is not a successful game test.
- At a task boundary, update `CurrentTask.md` with result, evidence, limits, and next action within the approved scope. Link the GitHub issue. Keep detailed output in ignored `Artifacts/AIWorkflow/`; never share credentials, private chat databases, raw conversations, or license logs.
- After an interruption, inspect the saved run. Completed stages are never automatically repeated; an uncertain running stage requires a new explicit decision.
