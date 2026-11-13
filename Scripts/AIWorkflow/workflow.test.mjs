import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { childEnvironment, sha, acknowledge, decodeResult, acquireLock, runChild, changedFiles, view, assertNoMcpServers, googleMcpSources, lockOwner, recoveryWarning, windowsCommandLineLength, assertTrustedWorkspace, approvedRunId, prompt, LIMITS, CHECKPOINT, RUN_ID, GOOGLE_POLICY } from './workflow.mjs';

const context = { sha256: sha('test shared packet') };
const result = (role = 'worker') => ({ task_id: RUN_ID, context_sha256: context.sha256, checkpoint_digest: CHECKPOINT, readiness: 'INCOMPLETE', summary: 'Keep the current evidence and inspect existing journals.', next_step: 'Compare missing identities without starting a new Unity test.', evidence: ['Documentation/ValidationStatus.md'], limitations: ['Causality is unproven.'], review_status: role === 'worker' ? 'not_applicable' : 'approved' });
test('a different run requires an explicit scoped authorization and a safe ID', () => {
  assert.equal(approvedRunId({ id: 'checkpoint-20261113-02', scope: 'saved-checkpoint-read-only', approvedAt: '2026-11-13' }), 'checkpoint-20261113-02');
  for (const value of [{ id: '../escape', scope: 'saved-checkpoint-read-only', approvedAt: 'now' }, { id: 'checkpoint-20261113-02', scope: 'edit-game', approvedAt: 'now' }, { id: 'checkpoint-20261113-02', scope: 'saved-checkpoint-read-only' }]) assert.throws(() => approvedRunId(value));
});

test('API/provider overrides are removed case-insensitively without touching the parent', () => {
  const parent = { Path: 'keep', openai_api_key: 'secret', ANTHROPIC_BASE_URL: 'proxy', CLAUDE_CODE_USE_VERTEX: '1', GEMINI_API_KEY: 'secret', GOOGLE_APPLICATION_CREDENTIALS: 'file', CODEX_HOME: 'native-auth' };
  const clean = childEnvironment(parent);
  assert.equal(clean.Path, 'keep'); assert.equal(clean.CODEX_HOME, 'native-auth');
  for (const key of ['openai_api_key', 'ANTHROPIC_BASE_URL', 'CLAUDE_CODE_USE_VERTEX', 'GEMINI_API_KEY', 'GOOGLE_APPLICATION_CREDENTIALS']) assert.equal(clean[key], undefined);
  assert.equal(parent.GEMINI_API_KEY, 'secret'); assert.equal(clean.AGY_CLI_DISABLE_AUTO_UPDATE, 'true');
});
test('a parent agent session identity is not inherited by consultations', () => {
  const parent = { CLAUDECODE: '1', CLAUDE_CODE_SESSION_ID: 's', CLAUDE_CODE_MESSAGING_SOCKET: 'p', CLAUDE_CODE_MESSAGING_TOKEN: 't', CLAUDE_CODE_CHILD_SESSION: '1', CLAUDE_PID: '9', CLAUDE_EFFORT: 'xhigh', CLAUDE_CONFIG_DIR: 'keep', CODEX_HOME: 'keep' };
  const clean = childEnvironment(parent);
  for (const key of ['CLAUDECODE', 'CLAUDE_CODE_SESSION_ID', 'CLAUDE_CODE_MESSAGING_SOCKET', 'CLAUDE_CODE_MESSAGING_TOKEN', 'CLAUDE_CODE_CHILD_SESSION', 'CLAUDE_PID', 'CLAUDE_EFFORT']) assert.equal(clean[key], undefined, key);
  assert.equal(clean.CLAUDE_CONFIG_DIR, 'keep'); assert.equal(clean.CODEX_HOME, 'keep');
});
test('Google policy disables credit fallback and every supported action namespace', () => {
  assert.equal(GOOGLE_POLICY.useG1Credits, false); assert.equal(GOOGLE_POLICY.toolPermission, 'strict');
  for (const action of ['read_file', 'write_file', 'command', 'read_url', 'execute_url', 'mcp']) assert.ok(GOOGLE_POLICY.permissions.deny.includes(`${action}(*)`));
  assert.ok(!GOOGLE_POLICY.permissions.deny.includes('unsandboxed(*)'), 'consumer CLI does not support this business-only action');
});
test('headless consultation refuses any MCP definition in every Google source before a model call', () => {
  assert.throws(() => assertNoMcpServers({ mcpServers: { unity: {} } }), /unity/);
  // Runs 02/03: a disabled `unity` entry still produced a running instance, so disabled entries also block.
  assert.throws(() => assertNoMcpServers({ mcpServers: { unity: { disabled: true } } }), /unity/);
  assert.throws(() => assertNoMcpServers({ security: {}, mcpServers: { 'unity-mcp': { command: 'x' } } }, 'settings.json'), /settings\.json defines: unity-mcp/);
  assert.throws(() => assertNoMcpServers(null)); assert.throws(() => assertNoMcpServers({ mcpServers: 'x' }));
  assert.doesNotThrow(() => assertNoMcpServers({ mcpServers: {} }));
  assert.doesNotThrow(() => assertNoMcpServers({ trustedWorkspaces: [] }), 'a settings file without MCP servers is fine');
  const sources = googleMcpSources('C:/home', 'C:/game').map(f => f.replaceAll('\\', '/'));
  for (const expected of ['C:/home/.gemini/config/mcp_config.json', 'C:/home/.gemini/settings.json', 'C:/game/.gemini/settings.json']) assert.ok(sources.includes(expected), expected);
});
test('metadata availability cannot stand in for completed project trust', () => {
  assert.throws(() => assertTrustedWorkspace([], 'C:/work/game'), /trust/);
  assert.throws(() => assertTrustedWorkspace(['C:/work'], 'C:/work/game'), /trust/);
  assert.doesNotThrow(() => assertTrustedWorkspace(['c:\\WORK\\game\\'], 'C:/work/game'));
});
test('same packet and historical identity are mandatory', () => {
  assert.deepEqual(acknowledge(result(), context, 'worker'), result());
  for (const [key, value] of [['task_id', 'other'], ['context_sha256', 'other'], ['checkpoint_digest', 'other'], ['readiness', 'PASS']]) assert.throws(() => acknowledge({ ...result(), [key]: value }, context, 'worker'), /acknowledgement/);
});
test('malformed or oversized handoffs are rejected', () => {
  assert.throws(() => acknowledge({ ...result(), evidence: [] }, context, 'worker'));
  assert.throws(() => acknowledge({ ...result(), summary: 'x'.repeat(2501) }, context, 'worker'));
  assert.throws(() => acknowledge({ ...result(), review_status: 'approved' }, context, 'worker'));
});
test('Google structured response and Claude reviewed response are decoded', () => {
  const google = decodeResult('google', JSON.stringify({ status: 'SUCCESS', structured_output: result(), usage: { input_tokens: 10 } }), '', context);
  assert.equal(google.usage.input_tokens, 10);
  const claude = decodeResult('claude', JSON.stringify({ subtype: 'success', result: JSON.stringify(result('reviewer')), model: 'claude-opus-test', usage: { output_tokens: 20 } }), '', context);
  assert.equal(claude.result.review_status, 'approved');
});
test('exit-zero soft denial, tool attempts and provider errors are failures', () => {
  const body = { status: 'SUCCESS', structured_output: result() };
  assert.throws(() => decodeResult('google', JSON.stringify(body), 'tool permission denied', context));
  assert.throws(() => decodeResult('google', JSON.stringify({ ...body, permission_denials: [{ tool_name: 'write_to_file' }] }), '', context));
  assert.throws(() => decodeResult('google', JSON.stringify({ ...body, tool_calls: [{}] }), '', context));
  assert.throws(() => decodeResult('google', JSON.stringify({ ...body, error: 'quota' }), '', context));
  assert.throws(() => decodeResult('google', 'not json', '', context));
});
test('only the CLI answer-submission tool is accepted', () => {
  const body = { status: 'SUCCESS', structured_output: result() };
  assert.doesNotThrow(() => decodeResult('google', JSON.stringify({ ...body, tool_calls: [{ name: 'finish' }] }), '', context));
  assert.doesNotThrow(() => decodeResult('claude', JSON.stringify({ result: JSON.stringify(result('reviewer')), tool_uses: [{ name: 'StructuredOutput' }] }), '', context));
  for (const call of [{ name: 'view_file' }, { name: 'finish_and_run' }, { tool_name: 'run_command' }, {}]) assert.throws(() => decodeResult('google', JSON.stringify({ ...body, tool_calls: [{ name: 'finish' }, call] }), '', context), /tool use/);
});
test('Flash is told how to submit instead of a contradictory blanket tool ban', () => {
  const packet = { sha256: context.sha256, text: 'context' };
  const worker = prompt(packet, 'worker');
  assert.match(worker, /calling the `finish` tool exactly once/); assert.doesNotMatch(worker, /Do not call tools/);
  assert.match(worker, /Do not read\/write files, run commands, browse, use MCP/);
  assert.doesNotMatch(prompt(packet, 'reviewer', result()), /Do not call tools/);
  assert.ok(LIMITS.googleTimeoutMs > 72000 + 60000, 'run 04 thinking alone exceeded 72 s');
});
test('wrong provider model does not silently pass', () => {
  assert.throws(() => decodeResult('claude', JSON.stringify({ result: JSON.stringify(result('reviewer')), modelUsage: { 'claude-haiku-x': {} } }), '', context), /haiku/);
  const reviewed = decodeResult('claude', JSON.stringify({ result: JSON.stringify(result('reviewer')), modelUsage: { 'claude-haiku-x': {}, 'claude-opus-x': {} } }), '', context);
  assert.equal(reviewed.modelVerified, true);
  const unreported = decodeResult('google', JSON.stringify({ status: 'SUCCESS', structured_output: result() }), '', context);
  assert.equal(unreported.modelVerified, false); assert.equal(unreported.reportedModel, null);
  assert.throws(() => decodeResult('google', JSON.stringify({ response: JSON.stringify(result()), model: 'claude-opus' }), '', context));
  assert.throws(() => decodeResult('claude', JSON.stringify({ result: JSON.stringify(result('reviewer')), model: 'claude-haiku' }), '', context));
});
test('lock excludes a second run and can be released', () => {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'workflow-lock-'));
  const file = path.join(dir, 'lock'); const release = acquireLock(file);
  assert.throws(() => acquireLock(file)); release();
  const releaseAgain = acquireLock(file); releaseAgain();
  fs.rmdirSync(dir);
});
test('source inventory comparison catches edits, additions and deletions', () => {
  assert.deepEqual(changedFiles({ a: '1', b: '2' }, { a: '3', c: '4' }).sort(), ['a', 'b', 'c']);
  assert.deepEqual(changedFiles({ a: '1' }, { a: '1' }), []);
});
test('process failure never triggers a retry', async () => {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'workflow-failure-'));
  const file = path.join(dir, 'count');
  await assert.rejects(runChild(process.execPath, ['-e', 'require("fs").appendFileSync(process.argv[1],"once"); process.exit(7)', file], { timeoutMs: 3000 }), /exited 7/);
  assert.equal(fs.readFileSync(file, 'utf8'), 'once'); fs.unlinkSync(file); fs.rmdirSync(dir);
});
test('a hung process is stopped at its timeout', async () => {
  await assert.rejects(runChild(process.execPath, ['-e', 'setInterval(()=>{},1000)'], { timeoutMs: 150 }), /timeout/);
});
test('a live provider permission failure is stopped immediately', async () => {
  await assert.rejects(runChild(process.execPath, ['-e', 'process.stderr.write("permission denied");setInterval(()=>{},1000)'], { timeoutMs: 3000, stopOnProviderFailure: true }), /permission\/authentication\/quota failure/);
});
test('cancellation stops only the child started by the runner', async () => {
  let cancelled = false; const timer = setTimeout(() => { cancelled = true; }, 100);
  try { await assert.rejects(runChild(process.execPath, ['-e', 'setInterval(()=>{},1000)'], { timeoutMs: 3000, cancel: () => cancelled }), /cancelled/); }
  finally { clearTimeout(timer); }
});
test('unbounded output is stopped', async () => {
  await assert.rejects(runChild(process.execPath, ['-e', 'process.stdout.write("x".repeat(100000)); setInterval(()=>{},1000)'], { timeoutMs: 3000, outputBytes: 1000 }), /output limit/);
});
test('argv and stdin are passed literally without invoking a shell', async () => {
  const literal = 'quotes " and $() & | ; are data';
  const output = await runChild(process.execPath, ['-e', 'let s="";process.stdin.on("data",d=>s+=d);process.stdin.on("end",()=>console.log(JSON.stringify([process.argv[1],process.argv[2],s])))', '', literal], { input: literal, timeoutMs: 3000 });
  assert.deepEqual(JSON.parse(output.stdout), ['', literal, literal]);
});
test('display reports the recorded state and does not manufacture a completed result', () => {
  const rendered = view({ status: 'ready', title: 'Example', message: 'Waiting', updatedAt: 'now', stages: [{ name: 'Flash', status: 'waiting', requestedModel: 'Flash', attempts: 0 }] });
  assert.match(rendered, /waiting/); assert.match(rendered, /INCOMPLETE/); assert.doesNotMatch(rendered, /Flash delivered/);
});
test('a lock left by a dead process is reported as stale without being removed', () => {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'workflow-stale-'));
  const file = path.join(dir, 'lock');
  assert.equal(lockOwner(file), null);
  const release = acquireLock(file); assert.equal(lockOwner(file).alive, true); release();
  fs.writeFileSync(file, JSON.stringify({ pid: 2147483646 }));
  assert.equal(lockOwner(file).alive, false); assert.ok(fs.existsSync(file));
  fs.writeFileSync(file, ''); assert.equal(lockOwner(file).alive, false);
  fs.unlinkSync(file); fs.rmdirSync(dir);
});
test('an interrupted running manifest is reported as uncertain, never as done', () => {
  const manifest = { status: 'running', stages: [{ name: 'Flash', status: 'running' }] };
  assert.match(recoveryWarning(manifest, { pid: 1, alive: false }), /STALE LOCK[\s\S]*Flash is UNCERTAIN/);
  assert.match(recoveryWarning(manifest, null), /UNCERTAIN/);
  assert.equal(recoveryWarning(manifest, { pid: 1, alive: true }), '');
  assert.equal(recoveryWarning({ status: 'failed', stages: [] }, null), '');
});
test('Windows command-line estimate counts escapes conservatively', () => {
  assert.equal(windowsCommandLineLength('a', ['b']), 8);
  assert.equal(windowsCommandLineLength('a', ['"\\']), 4 + 2 + 2 + 3);
  assert.ok(windowsCommandLineLength('agy.exe', ['x'.repeat(32000)]) > 32000);
});
test('multi-byte UTF-8 split across output chunks is decoded intact', async () => {
  const output = await runChild(process.execPath, ['-e', 'process.stdout.write(Buffer.from([0xC3]));setTimeout(()=>process.stdout.write(Buffer.from([0xA3])),80)'], { timeoutMs: 3000 });
  assert.equal(output.stdout, 'ã');
});
