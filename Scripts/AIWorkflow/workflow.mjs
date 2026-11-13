import fs from 'node:fs';
import path from 'node:path';
import os from 'node:os';
import crypto from 'node:crypto';
import { spawn, spawnSync } from 'node:child_process';
import { fileURLToPath, pathToFileURL } from 'node:url';

export const ROOT = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../..');
export function approvedRunId(value) {
  if (!value || !/^checkpoint-[0-9]{8}-[0-9]{2}$/.test(value.id) || value.scope !== 'saved-checkpoint-read-only' || !value.approvedAt) throw new Error('Invalid explicit run authorization.');
  return value.id;
}
const activeTaskFile = path.join(ROOT, 'Artifacts/AIWorkflow/active-task.json');
export const RUN_ID = fs.existsSync(activeTaskFile) ? approvedRunId(JSON.parse(fs.readFileSync(activeTaskFile, 'utf8'))) : 'checkpoint-20261113-01';
export const CHECKPOINT = '17ca184c5c972cf38a2a112045f453da9335cea3fc54fe0f7acc3b52b2ccbd61';
export const BOARD = 'https://github.com/users/kenzorxuauj/projects/1';
export const LIMITS = Object.freeze({ invocations: 2, timeoutMs: 180000, googleTimeoutMs: 240000, promptChars: 27500, outputBytes: 192000, resultChars: 5500 });
export const GOOGLE_POLICY = Object.freeze({
  useG1Credits: false, modelProvider: '', agentMode: '', toolPermission: 'strict', trustedWorkspaces: [ROOT],
  allowNonWorkspaceAccess: false, disableSlashCommands: true,
  permissions: { allow: [], ask: [], deny: ['read_file(*)', 'write_file(*)', 'command(*)', 'read_url(*)', 'execute_url(*)', 'mcp(*)'] }
});
const directory = path.join(ROOT, 'Artifacts/AIWorkflow');
const runDirectory = path.join(directory, 'runs', RUN_ID);
const manifestPath = path.join(runDirectory, 'run.json');
const currentView = path.join(directory, 'CurrentRun.md');
const lockPath = path.join(directory, 'workflow.lock');
const cancelPath = path.join(runDirectory, 'cancel.request');
const contextFiles = ['AGENTS.md', 'Documentation/AIWorkflow/CurrentTask.md', 'Documentation/ValidationStatus.md'];
const apiEnvironment = ['OPENAI_API_KEY', 'OPENAI_BASE_URL', 'CODEX_API_KEY', 'CODEX_ACCESS_TOKEN', 'ANTHROPIC_API_KEY', 'ANTHROPIC_AUTH_TOKEN', 'ANTHROPIC_BASE_URL', 'CLAUDE_CODE_OAUTH_TOKEN', 'CLAUDE_CODE_USE_BEDROCK', 'CLAUDE_CODE_USE_VERTEX', 'CLAUDE_CODE_USE_FOUNDRY', 'GEMINI_API_KEY', 'GOOGLE_AI_API_KEY', 'GOOGLE_API_KEY', 'GOOGLE_APPLICATION_CREDENTIALS', 'GOOGLE_CLOUD_PROJECT', 'GCLOUD_PROJECT'];

const PROVIDER_FAILURE = /(permission[^\n]*(denied|cannot)|soft.denied|authentication required|quota[^\n]*(exhausted|exceeded)|rate.limit[^\n]*(exceeded|reached))/i;
export const sha = data => crypto.createHash('sha256').update(data).digest('hex');
export function writeJson(file, value) {
  fs.mkdirSync(path.dirname(file), { recursive: true });
  const temporary = file + '.writing-' + process.pid;
  fs.writeFileSync(temporary, JSON.stringify(value, null, 2) + '\n');
  fs.renameSync(temporary, file);
}
function readJson(file) { return JSON.parse(fs.readFileSync(file, 'utf8')); }
// Every file the Google CLI may load MCP server definitions from. Runs 01-03 proved that checking only
// config/mcp_config.json is insufficient: the legacy ~/.gemini/settings.json still started `unity-mcp`,
// and the CLI log showed each headless turn waiting for it ("still connecting") until the print timeout.
export function googleMcpSources(home = process.env.USERPROFILE || os.homedir(), root = ROOT) {
  return [path.join(home, '.gemini/config/mcp_config.json'), path.join(home, '.gemini/settings.json'), path.join(root, '.gemini/settings.json')];
}
// Any defined server blocks a read-only consultation, even with `disabled: true`: after the approved
// disable step the CLI log still closed a running `unity` instance in runs 02 and 03.
export function assertNoMcpServers(configuration, label = 'Google configuration') {
  if (!configuration || typeof configuration !== 'object' || Array.isArray(configuration)) throw new Error('Cannot verify Google MCP startup isolation: ' + label);
  if (configuration.mcpServers === undefined) return;
  if (!configuration.mcpServers || typeof configuration.mcpServers !== 'object') throw new Error('Cannot verify Google MCP startup isolation: ' + label);
  const names = Object.keys(configuration.mcpServers);
  if (names.length) throw new Error(`Read-only consultation requires no MCP server definitions; ${label} defines: ${names.join(', ')}. Even disabled entries were observed starting. Back up and remove them only after a separate approval.`);
}
export function lockOwner(file = lockPath) {
  if (!fs.existsSync(file)) return null;
  let owner = {};
  try { owner = readJson(file); } catch { /* A lock written by a killed process may be empty. */ }
  let alive = false;
  if (Number.isInteger(owner.pid)) { try { process.kill(owner.pid, 0); alive = true; } catch (error) { alive = error.code === 'EPERM'; } }
  return { ...owner, alive };
}
export function windowsCommandLineLength(command, args) {
  // Conservative CreateProcess estimate: surrounding quotes plus one escape for every quote or backslash.
  return [command, ...args].reduce((total, value) => total + String(value).length + (String(value).match(/["\\]/g)?.length ?? 0) + 3, 0);
}
export function assertTrustedWorkspace(trustedWorkspaces, root = ROOT) {
  const normalize = value => path.win32.normalize(String(value)).replace(/[\\/]+$/, '').toLowerCase();
  if (!Array.isArray(trustedWorkspaces) || !trustedWorkspaces.some(value => typeof value === 'string' && normalize(value) === normalize(root))) throw new Error('Google CLI has not recorded trust for this exact workspace. Complete its explicit trust prompt before model calls.');
}
// Identity of a parent agent session (e.g. when the runner is started from a Claude chat in Zed). A child
// consultation must be independent: it must not inherit the parent's session ID or messaging socket/token.
// Login/config locations such as CLAUDE_CONFIG_DIR and CODEX_HOME are deliberately kept.
const parentSessionEnvironment = /^(CLAUDECODE|CLAUDE_PID|CLAUDE_EFFORT|CLAUDE_AGENT_SDK_VERSION|CLAUDE_CODE_(SESSION_ID|SESSION_ATTENDED|CHILD_SESSION|ENTRYPOINT|EXECPATH|EXECUTABLE|EMIT_SESSION_STATE_EVENTS|STARTUP_FAILURE_RESULTS|MESSAGING_\w+))$/i;
export function childEnvironment(environment = process.env) {
  const clean = { ...environment };
  for (const key of Object.keys(clean)) if (apiEnvironment.some(name => name.toLowerCase() === key.toLowerCase()) || parentSessionEnvironment.test(key)) delete clean[key];
  clean.AGY_CLI_DISABLE_AUTO_UPDATE = 'true';
  clean.DISABLE_AUTOUPDATER = '1';
  clean.NO_COLOR = '1';
  return clean;
}
function assertRoot() {
  if (!fs.existsSync(path.join(ROOT, 'Assets/Game')) || !fs.existsSync(path.join(ROOT, '.git'))) throw new Error('Not the approved game checkout.');
  const branch = spawnSync('git', ['-C', ROOT, 'branch', '--show-current'], { encoding: 'utf8', windowsHide: true });
  if (branch.status !== 0 || branch.stdout.trim() !== 'fix/readiness-hardening') throw new Error('Wrong or unknown branch; expected fix/readiness-hardening.');
}
function tools() {
  const app = process.env.APPDATA || path.join(os.homedir(), 'AppData/Roaming');
  const local = process.env.LOCALAPPDATA || path.join(os.homedir(), 'AppData/Local');
  const settings = readJson(path.join(app, 'Zed/settings.json'));
  const servers = settings.agent_servers;
  const result = {
    google: servers?.Antigravity?.command,
    claude: servers?.Claude?.env?.CLAUDE_CODE_EXECUTABLE,
    codex: servers?.Codex?.env?.CODEX_PATH
  };
  const expected = { google: path.join(local, 'agy/bin/agy.exe'), claude: path.join(app, 'npm/node_modules/@anthropic-ai/claude-code/bin/claude.exe'), codex: path.join(local, 'Programs/OpenAI/Codex/bin/codex.exe') };
  for (const key of Object.keys(result)) {
    if (!result[key] || path.resolve(result[key]).toLowerCase() !== path.resolve(expected[key]).toLowerCase() || !fs.existsSync(result[key])) throw new Error(`Unverified installed ${key} executable.`);
  }
  return result;
}
export function inventory(root = ROOT) {
  const files = {};
  const walk = dir => {
    for (const item of fs.readdirSync(dir, { withFileTypes: true })) {
      const full = path.join(dir, item.name);
      if (item.isSymbolicLink()) throw new Error('Unexpected link in protected source: ' + full);
      if (item.isDirectory()) walk(full);
      else if (item.isFile()) files[path.relative(root, full).replaceAll('\\', '/')] = sha(fs.readFileSync(full));
    }
  };
  for (const part of ['Assets', 'Scripts', 'ProjectSettings', 'Packages/dev.purrnet.purrdiction']) walk(path.join(root, part));
  for (const part of ['Packages/manifest.json', 'Packages/packages-lock.json']) files[part] = sha(fs.readFileSync(path.join(root, part)));
  return files;
}
export function changedFiles(before, after) {
  return [...new Set([...Object.keys(before), ...Object.keys(after)])].filter(name => before[name] !== after[name]);
}
export function contextPacket(root = ROOT) {
  const files = contextFiles.map(name => {
    const text = fs.readFileSync(path.join(root, name), 'utf8');
    return { name, sha256: sha(text), text };
  });
  const text = files.map(f => `\n--- SHARED FILE: ${f.name} ---\n${f.text}`).join('\n');
  if (text.length > 22000) throw new Error('Shared context exceeds the approved size; reduce it before a new run.');
  return { files: files.map(({ name, sha256 }) => ({ name, sha256 })), text, sha256: sha(text) };
}
export function acknowledge(value, context, role) {
  if (!value || typeof value !== 'object' || Array.isArray(value)) throw new Error('Result is not an object.');
  if (value.task_id !== RUN_ID || value.context_sha256 !== context.sha256 || value.checkpoint_digest !== CHECKPOINT || value.readiness !== 'INCOMPLETE') throw new Error('Shared memory acknowledgement failed.');
  for (const key of ['summary', 'next_step']) if (typeof value[key] !== 'string' || value[key].length < 10 || value[key].length > 2500) throw new Error('Invalid result: ' + key);
  for (const key of ['evidence', 'limitations']) if (!Array.isArray(value[key]) || value[key].length < 1 || value[key].length > 6 || value[key].some(x => typeof x !== 'string' || x.length > 500)) throw new Error('Invalid result: ' + key);
  if (!(role === 'worker' ? value.review_status === 'not_applicable' : ['approved', 'revise'].includes(value.review_status))) throw new Error('Invalid review decision.');
  if (JSON.stringify(value).length > LIMITS.resultChars) throw new Error('Result too long.');
  return value;
}
export function decodeResult(provider, stdout, stderr, context) {
  if (PROVIDER_FAILURE.test(stderr)) throw new Error('Provider reported a permission, authentication, or quota failure.');
  let envelope;
  try { envelope = JSON.parse(stdout.trim()); } catch { throw new Error('Provider output is not valid JSON.'); }
  if (envelope.is_error || envelope.error || (envelope.status && !['SUCCESS', 'success', 'completed'].includes(envelope.status))) throw new Error('Provider reported an unsuccessful result.');
  if (envelope.permission_denials?.length) throw new Error('A tool permission was denied.');
  // The CLI's own answer-submission call (`finish` / StructuredOutput) is expected; anything else is a violation.
  const submissionTool = call => /^(finish|StructuredOutput)$/.test(String(call?.name ?? call?.tool_name ?? call?.function?.name ?? ''));
  if ([...(envelope.tool_calls ?? []), ...(envelope.tool_uses ?? [])].some(call => !submissionTool(call))) throw new Error('Unexpected tool use.');
  // Observed Google envelopes carry no `model`; Claude reports models as `modelUsage` keys. Record whether
  // the requested model was actually evidenced instead of implying a verification that did not happen.
  const reported = envelope.model ? [String(envelope.model)] : Object.keys(envelope.modelUsage ?? {});
  const expected = provider === 'google' ? /gemini-3\.8-flash/ : /opus/;
  if (reported.length && !reported.some(name => expected.test(name))) throw new Error(`Unexpected ${provider === 'google' ? 'Google' : 'Claude'} model: ${reported.join(', ')}`);
  let value = envelope.structured_output ?? envelope.response ?? envelope.result;
  if (typeof value === 'string') {
    const text = value.trim().replace(/^```(?:json)?\s*/, '').replace(/\s*```$/, '');
    try { value = JSON.parse(text); } catch { throw new Error('Final response is not valid structured JSON.'); }
  }
  return { result: acknowledge(value, context, provider === 'google' ? 'worker' : 'reviewer'), usage: envelope.usage ?? null, modelUsage: envelope.modelUsage ?? null, reportedModel: reported.join(', ') || null, modelVerified: reported.length > 0, turns: envelope.num_turns ?? null };
}
export function acquireLock(file = lockPath) {
  fs.mkdirSync(path.dirname(file), { recursive: true });
  const descriptor = fs.openSync(file, 'wx');
  fs.writeFileSync(descriptor, JSON.stringify({ pid: process.pid, runId: RUN_ID, startedAt: new Date().toISOString() }));
  return () => { fs.closeSync(descriptor); fs.unlinkSync(file); };
}
export function runChild(command, args, options = {}) {
  return new Promise((resolve, reject) => {
    const child = spawn(command, args, { cwd: options.cwd || ROOT, env: options.env || childEnvironment(), shell: false, windowsHide: true, stdio: ['pipe', 'pipe', 'pipe'] });
    let stdout = '', stderr = '', done = false, stopping;
    // Decode as a stream so a multi-byte UTF-8 character split across chunks is not corrupted.
    child.stdout.setEncoding('utf8'); child.stderr.setEncoding('utf8');
    const stop = reason => {
      if (done || stopping) return;
      stopping = reason;
      if (process.platform === 'win32' && child.pid) spawnSync('taskkill.exe', ['/PID', String(child.pid), '/T', '/F'], { windowsHide: true, stdio: 'ignore', timeout: 2000 });
      // The process handle remains ours even if taskkill is unavailable in a sandbox.
      child.kill('SIGKILL');
    };
    const timeout = setTimeout(() => stop('timeout'), options.timeoutMs || LIMITS.timeoutMs);
    const cancellation = setInterval(() => { if (options.cancel?.()) stop('cancelled'); }, 150);
    const finish = (error, result) => { if (done) return; done = true; clearTimeout(timeout); clearInterval(cancellation); error ? reject(error) : resolve(result); };
    child.stdout.on('data', data => { stdout += data; if (Buffer.byteLength(stdout) + Buffer.byteLength(stderr) > (options.outputBytes || LIMITS.outputBytes)) stop('output limit'); });
    child.stderr.on('data', data => {
      stderr += data;
      if (options.stopOnProviderFailure && PROVIDER_FAILURE.test(stderr)) stop('provider permission/authentication/quota failure');
      if (Buffer.byteLength(stdout) + Buffer.byteLength(stderr) > (options.outputBytes || LIMITS.outputBytes)) stop('output limit');
    });
    child.on('error', error => finish(error));
    child.on('close', code => {
      options.onOutput?.({ stdout, stderr, code });
      if (stopping) finish(new Error(stopping));
      else if (code !== 0) finish(new Error(`Provider exited ${code}: ${stderr.slice(-1200)}`));
      else finish(null, { stdout, stderr });
    });
    if (options.input) child.stdin.end(options.input); else child.stdin.end();
    child.stdin.on('error', () => {});
  });
}
function schema(context) {
  return {
    type: 'object', additionalProperties: false,
    required: ['task_id', 'context_sha256', 'checkpoint_digest', 'readiness', 'summary', 'next_step', 'evidence', 'limitations', 'review_status'],
    properties: {
      task_id: { type: 'string', enum: [RUN_ID] }, context_sha256: { type: 'string', enum: [context.sha256] }, checkpoint_digest: { type: 'string', enum: [CHECKPOINT] }, readiness: { type: 'string', enum: ['INCOMPLETE'] },
      summary: { type: 'string', maxLength: 2500 }, next_step: { type: 'string', maxLength: 2500 },
      evidence: { type: 'array', minItems: 1, maxItems: 6, items: { type: 'string', maxLength: 500 } }, limitations: { type: 'array', minItems: 1, maxItems: 6, items: { type: 'string', maxLength: 500 } }, review_status: { type: 'string', enum: ['not_applicable', 'approved', 'revise'] }
    }
  };
}
export function prompt(context, stage, worker) {
  const instruction = stage === 'worker'
    ? 'You are Gemini Flash, the delegated worker. Follow the Codex plan in CurrentTask.md. Recommend one bounded OFFLINE investigation of the 87 missing legal actions using existing journals. Name observed boundaries, missing evidence and stop conditions. Do not execute the investigation. review_status must be not_applicable.'
    : `You are Claude, the independent architect reviewer. Review the Flash recommendation below against the shared files. Flag unsupported causality, repetition of accepted tests, scope expansion or lost evidence. Return an improved next step if needed. Set review_status to approved or revise.\nFLASH HANDOFF:\n${JSON.stringify(worker)}`;
  // Run 04: with --json-schema the Google CLI returns structured output through its `finish` tool. A blanket
  // "do not call tools" made Flash deliberate past the deadline about whether `finish` was allowed.
  const submission = stage === 'worker'
    ? 'Submit the JSON object by calling the `finish` tool exactly once; `finish` is the only permitted tool.'
    : 'Return the JSON object as your structured final answer; the structured-output mechanism is the only permitted tool.';
  const value = `READ-ONLY SUBSCRIPTION DEMONSTRATION. Task ${RUN_ID}. Shared context SHA-256 ${context.sha256}.\n${instruction}\nUse only the included context; it is complete, so keep deliberation brief. ${submission} Do not read/write files, run commands, browse, use MCP, delegate, or ask for approval. Respond in concise English, at most 350 words, as the required JSON object. Echo the exact task_id, context_sha256, checkpoint_digest and readiness INCOMPLETE. Preserve historical validation identity; this is a recommendation, not a runtime test.\n${context.text}`;
  if (value.length > LIMITS.promptChars) throw new Error('Prompt size limit exceeded before invocation.');
  return value;
}
export function view(manifest) {
  const updated = Number.isNaN(Date.parse(manifest.updatedAt)) ? manifest.updatedAt : new Intl.DateTimeFormat('en-GB', { timeZone: 'America/Sao_Paulo', dateStyle: 'medium', timeStyle: 'short' }).format(new Date(manifest.updatedAt)) + ' (São Paulo)';
  const rows = manifest.stages.map(s => `| ${s.name} | ${s.status} | ${s.requestedModel} | ${s.attempts} |`).join('\n');
  const results = manifest.stages.filter(s => s.result).map(s => `## ${s.name}\n\n${s.result.summary}\n\n**Next step:** ${s.result.next_step}\n\n**Evidence:** ${s.result.evidence.join('; ')}\n\n**Limits:** ${s.result.limitations.join('; ')}\n${s.attempts ? `\n**Model reported by CLI:** ${s.modelVerified ? s.reportedModel : 'not reported (unverified)'}\n` : ''}`).join('\n');
  return `# Game workflow — ${manifest.status}\n\n**Task:** ${RUN_ID} · ${manifest.title}\n\n[Private task board](${BOARD}) · [Shared task](../../Documentation/AIWorkflow/CurrentTask.md)\n\n| Agent | State | Requested model / source | Auxiliary calls |\n| --- | --- | --- | --- |\n${rows}\n\n**Approved auxiliary budget:** ${LIMITS.invocations} invocations maximum, one per stage. No runner retries.\n\n**Game readiness:** INCOMPLETE. This run does not start Unity or edit gameplay.\n\n**Current message:** ${manifest.message}\n\n**Updated:** ${updated}\n\n${results}\n## Recovery\n\nOpen this file or run \`node Scripts/AIWorkflow/workflow.mjs status\`. Neither calls a model. A completed, failed or interrupted invocation is not automatically repeated. Local receipt: \`Artifacts/AIWorkflow/runs/${RUN_ID}/run.json\`.\n`;
}
// Read-only diagnosis after a killed runner. Never rewrites the manifest or deletes the lock automatically.
export function recoveryWarning(manifest, owner) {
  const lines = [];
  if (owner && !owner.alive) lines.push(`STALE LOCK: runner process ${owner.pid ?? '(unknown)'} is no longer alive. Delete Artifacts/AIWorkflow/workflow.lock only after inspecting this run.`);
  if (manifest.status === 'running' && !(owner && owner.alive)) {
    const uncertain = manifest.stages.filter(s => s.status === 'running').map(s => s.name).join(', ') || 'unknown stage';
    lines.push(`INTERRUPTED: the manifest says running but no live runner owns it. ${uncertain} is UNCERTAIN and may have used allowance. It will not be repeated automatically; inspect events.jsonl and decide explicitly.`);
  }
  return lines.join('\n');
}
function save(manifest) {
  manifest.updatedAt = new Date().toISOString();
  writeJson(manifestPath, manifest);
  fs.writeFileSync(currentView, view(manifest));
}
function event(type, detail) { fs.appendFileSync(path.join(runDirectory, 'events.jsonl'), JSON.stringify({ at: new Date().toISOString(), type, ...detail }) + '\n'); }
function draw(manifest) {
  if (process.stdout.isTTY) process.stdout.write('\x1b[2J\x1b[H');
  console.log(`PURRNET | ${manifest.status.toUpperCase()} | ${RUN_ID}\n`);
  for (const s of manifest.stages) console.log(`${s.status.padEnd(12)} ${s.name.padEnd(24)} ${s.requestedModel}`);
  console.log(`\n${manifest.message}\n\nReadiness: INCOMPLETE | No gameplay edits or Unity runs\nBoard: ${BOARD}\nLive view: Artifacts/AIWorkflow/CurrentRun.md\n`);
}
function prepare() {
  assertRoot();
  if (fs.existsSync(manifestPath)) {
    const existing = readJson(manifestPath);
    if (existing.status !== 'ready' || existing.stages.slice(1).some(s => s.attempts > 0)) { save(existing); draw(existing); return; }
    // Refresh the not-yet-started packet only. Never reset an attempted invocation.
  }
  const context = contextPacket();
  const installed = tools();
  const manifest = {
    id: RUN_ID, title: 'Choose the next validation step from the saved checkpoint', status: 'ready', message: 'Prepared. Awaiting preflight and the one-time approved run.',
    createdAt: new Date().toISOString(), root: ROOT, board: BOARD, historicalCheckpoint: CHECKPOINT,
    sourceRevision: spawnSync('git', ['rev-parse', 'HEAD'], { cwd: ROOT, encoding: 'utf8', windowsHide: true }).stdout.trim(),
    context, executableHashes: Object.fromEntries(Object.entries(installed).map(([key, file]) => [key, sha(fs.readFileSync(file))])), limits: LIMITS,
    stages: [
      { name: 'Codex — architect', status: 'done', requestedModel: 'Current Codex conversation', attempts: 0, source: 'User-approved plan authored in the current conversation; no new Codex invocation.', result: { summary: 'Use the saved checkpoint to recommend the next offline investigation; preserve accepted functional work and the unresolved capacity failure.', next_step: 'Flash drafts the bounded procedure; Claude reviews its evidence, scope and causality.', evidence: ['Documentation/AIWorkflow/CurrentTask.md', 'Documentation/ValidationStatus.md'], limitations: ['This is a plan, not execution or a game acceptance result.'] } },
      { name: 'Gemini Flash — worker', status: 'waiting', requestedModel: 'gemini-3.8-flash-high / high', attempts: 0 },
      { name: 'Claude — reviewer', status: 'waiting', requestedModel: 'opus (account currently lists Opus 5.5) / high', attempts: 0 }
    ]
  };
  fs.mkdirSync(runDirectory, { recursive: true });
  writeJson(path.join(runDirectory, 'response.schema.json'), schema(context));
  save(manifest); event('prepared', { contextSha256: context.sha256, auxiliaryInvocationLimit: 2 }); draw(manifest);
}
async function preflight(manifest) {
  assertRoot();
  const installed = tools();
  const context = contextPacket();
  if (context.sha256 !== manifest.context.sha256) throw new Error('Shared context changed since preparation; this authorization packet is frozen.');
  for (const [name, file] of Object.entries(installed)) if (sha(fs.readFileSync(file)) !== manifest.executableHashes[name]) throw new Error('Executable changed: ' + name);
  const env = childEnvironment();
  for (const file of googleMcpSources()) {
    if (!fs.existsSync(file)) continue;
    let configuration;
    try { configuration = readJson(file); } catch { throw new Error('Cannot parse ' + file + ' to verify MCP isolation. No model was called.'); }
    assertNoMcpServers(configuration, file);
  }
  const auth = await runChild(installed.claude, ['--safe-mode', 'auth', 'status'], { env, timeoutMs: 20000 });
  const account = JSON.parse(auth.stdout);
  if (!account.loggedIn || account.authMethod !== 'claude.ai' || account.apiProvider !== 'firstParty' || account.subscriptionType !== 'pro') throw new Error('Claude subscription authentication is not the approved Pro login.');
  const confirmation = fs.existsSync(path.join(directory, 'billing-confirmation.json')) ? readJson(path.join(directory, 'billing-confirmation.json')) : {};
  if (confirmation.claudeExtraUsageDisabled !== true) throw new Error('Waiting for user confirmation that Claude Extra usage is disabled. No model was called.');
  if (confirmation.openaiAutomaticReloadDisabled !== true || confirmation.googleCliCreditFallbackDisabled !== true) throw new Error('Subscription-only billing controls are not all verified yet. No model was called.');
  const googleSettings = path.join(process.env.USERPROFILE, '.gemini/antigravity-cli/settings.json');
  const settings = readJson(googleSettings);
  assertTrustedWorkspace(settings.trustedWorkspaces);
  if (settings.modelProvider || settings.gcp) throw new Error('Google has an API/cloud provider override; review before running.');
  const models = await runChild(installed.google, ['--settings', JSON.stringify(GOOGLE_POLICY), 'models'], { env, timeoutMs: 20000 });
  if (!models.stdout.includes('gemini-3.8-flash-high')) throw new Error('Pinned Flash model is unavailable.');
  const receipt = { at: new Date().toISOString(), modelPrompts: 0, claude: { authMethod: account.authMethod, apiProvider: account.apiProvider, subscriptionType: account.subscriptionType, extraUsageDisabled: true }, google: { cachedLogin: true, apiEnvironmentRemoved: true, policy: GOOGLE_POLICY, pinnedModelAvailable: true }, contextSha256: context.sha256, executableHashes: manifest.executableHashes };
  writeJson(path.join(runDirectory, 'preflight.json'), receipt);
  return installed;
}
async function run() {
  if (!fs.existsSync(manifestPath)) throw new Error('Prepare the authorized task first.');
  const manifest = readJson(manifestPath);
  if (manifest.status !== 'ready' || manifest.stages.slice(1).some(s => s.attempts > 0)) {
    draw(manifest);
    throw new Error('This one-time run has already started or finished. No model was called. Inspect status; do not automatically retry.');
  }
  let release;
  try { release = acquireLock(); } catch {
    const owner = lockOwner();
    throw new Error(owner && !owner.alive ? 'A stale lock remains from a runner that is no longer alive. Inspect status and events.jsonl; no duplicate run was started.' : 'Another workflow owns the lock. Inspect status; no duplicate run was started.');
  }
  let interrupted = false;
  const cancel = () => { interrupted = true; };
  process.once('SIGINT', cancel); process.once('SIGTERM', cancel);
  let heartbeat, protectedFiles;
  try {
    const installed = await preflight(manifest);
    protectedFiles = inventory();
    writeJson(path.join(runDirectory, 'source-before.json'), protectedFiles);
    manifest.status = 'running'; manifest.message = 'Preflight passed. Flash is receiving the bounded shared context.'; save(manifest); draw(manifest);
    heartbeat = setInterval(() => { if (process.stdout.isTTY) { manifest.message = `Provider active; elapsed ${Math.round((Date.now() - Date.parse(manifest.stages.find(s => s.status === 'running')?.startedAt || new Date().toISOString())) / 1000)}s. Ctrl+C to cancel.`; draw(manifest); } }, 2000);
    for (const [index, provider] of [[1, 'google'], [2, 'claude']]) {
      if (interrupted || fs.existsSync(cancelPath)) throw new Error('cancelled');
      if (changedFiles(protectedFiles, inventory()).length) throw new Error('Protected source changed during the read-only run.');
      if (contextPacket().sha256 !== manifest.context.sha256) throw new Error('Shared memory changed during the run.');
      const stage = manifest.stages[index];
      if (stage.attempts !== 0) throw new Error('Duplicate invocation prevented.');
      const text = prompt(manifest.context, index === 1 ? 'worker' : 'reviewer', manifest.stages[1].result);
      fs.writeFileSync(path.join(runDirectory, `${provider}.prompt.txt`), text);
      // Native Google deadline stays 10 s inside the runner deadline so the CLI can report its own partial result.
      const args = provider === 'google'
        ? ['--settings', JSON.stringify(GOOGLE_POLICY), '--model', 'gemini-3.8-flash-high', '--effort', 'high', '--disable-slash-commands', '--output-format', 'json', '--json-schema', path.join(runDirectory, 'response.schema.json'), '--print-timeout', `${Math.floor(LIMITS.googleTimeoutMs / 1000) - 10}s`, '--print', text]
        : ['--print', '--safe-mode', '--tools', '', '--strict-mcp-config', '--mcp-config', '{"mcpServers":{}}', '--permission-mode', 'manual', '--permission-prompts', 'none', '--model', 'opus', '--effort', 'high', '--no-session-persistence', '--disable-slash-commands', '--output-format', 'json', '--json-schema', JSON.stringify(schema(manifest.context))];
      // Checked before the attempt is recorded: a spawn rejected by Windows must not consume the authorization.
      if (windowsCommandLineLength(installed[provider], args) > 32000) throw new Error('Command line would exceed the Windows limit; reduce the shared context. No model was called for this stage.');
      stage.status = 'running'; stage.startedAt = new Date().toISOString(); stage.attempts = 1;
      manifest.message = `${stage.name} is running. All file/command/web/MCP actions are disabled for this consultation.`;
      save(manifest); event('invocation-started', { provider, attempt: 1 }); draw(manifest);
      const response = await runChild(installed[provider], args, {
        input: provider === 'claude' ? text : undefined,
        timeoutMs: provider === 'google' ? LIMITS.googleTimeoutMs : LIMITS.timeoutMs,
        stopOnProviderFailure: true,
        cancel: () => interrupted || fs.existsSync(cancelPath),
        onOutput: output => {
          fs.writeFileSync(path.join(runDirectory, `${provider}.stdout.json`), output.stdout);
          fs.writeFileSync(path.join(runDirectory, `${provider}.stderr.txt`), output.stderr.replace(/(Bearer\s+|sk-ant-|sk-)[A-Za-z0-9._-]+/g, '[redacted]'));
        }
      });
      const result = decodeResult(provider, response.stdout, response.stderr, manifest.context);
      Object.assign(stage, result, { status: 'done', finishedAt: new Date().toISOString() });
      save(manifest); event('invocation-completed', { provider, memoryAcknowledged: true, usage: result.usage }); draw(manifest);
    }
    const changed = changedFiles(protectedFiles, inventory());
    writeJson(path.join(runDirectory, 'integrity.json'), { at: new Date().toISOString(), changed, sourceUnchanged: changed.length === 0 });
    if (changed.length) throw new Error('Protected source changed: ' + changed.join(', '));
    manifest.status = manifest.stages[2].result.review_status === 'approved' ? 'completed' : 'needs_review';
    manifest.message = manifest.status === 'completed' ? 'Flash delivered; Claude reviewed; both acknowledged the same saved context. Codex must assess the recommendation. No game test was run.' : 'The handoff completed, but Claude requested changes. Codex must assess the review; the runner will not repeat a model call.';
    save(manifest); event('run-finished', { status: manifest.status }); draw(manifest);
  } catch (error) {
    if (protectedFiles) {
      const changed = changedFiles(protectedFiles, inventory());
      writeJson(path.join(runDirectory, 'integrity.json'), { at: new Date().toISOString(), changed, sourceUnchanged: changed.length === 0 });
    }
    if (!manifest.stages.slice(1).some(s => s.attempts > 0)) {
      manifest.status = 'ready'; manifest.message = 'Preflight stopped: ' + error.message + ' No model was called.';
    } else {
      manifest.status = /cancelled/.test(error.message) ? 'cancelled' : 'failed'; manifest.message = error.message;
      for (const stage of manifest.stages) if (stage.status === 'running') stage.status = manifest.status;
    }
    save(manifest); event('stopped', { status: manifest.status, message: error.message }); draw(manifest); throw error;
  } finally {
    clearInterval(heartbeat); process.removeListener('SIGINT', cancel); process.removeListener('SIGTERM', cancel); release();
  }
}
async function main() {
  const command = process.argv[2] || 'status';
  if (command === 'prepare') prepare();
  else if (command === 'run') await run();
  else if (command === 'preflight') { const manifest = readJson(manifestPath); await preflight(manifest); console.log('Preflight passed. No model prompts sent.'); }
  else if (command === 'status') { if (!fs.existsSync(manifestPath)) console.log('No prepared workflow. No model was called.'); else { const manifest = readJson(manifestPath); draw(manifest); const warning = recoveryWarning(manifest, lockOwner()); if (warning) console.log(warning); } }
  else if (command === 'cancel') {
    const owner = lockOwner();
    if (!owner) console.log('No active workflow.');
    else if (!owner.alive) console.log(recoveryWarning(fs.existsSync(manifestPath) ? readJson(manifestPath) : { stages: [] }, owner) || 'The lock owner is no longer alive; nothing to cancel.');
    else { fs.writeFileSync(cancelPath, new Date().toISOString()); console.log('Cancellation requested for this workflow only.'); }
  }
  else throw new Error('Supported commands: prepare, preflight, run, status, cancel.');
}
if (process.argv[1] && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href) {
  main().catch(error => { console.error(error.message); process.exitCode = 1; });
}
