import { spawnSync } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';

export const owner = 'kenzorxuauj';
export const repository = 'kenzorxuauj/Purrnet-Purrdiction-Technician';
export const projectNumber = '1';
export const projectId = 'PVT_kwHOEjByIc4BrfEX';

export function gh(args, input) {
  const result = spawnSync(process.platform === 'win32' ? 'gh.exe' : 'gh', args, {
    input: input === undefined ? undefined : JSON.stringify(input), encoding: 'utf8', windowsHide: true, timeout: 45000,
    env: { ...process.env, GH_HOST: 'github.com' }, maxBuffer: 4 * 1024 * 1024
  });
  if (result.error || result.status !== 0) throw new Error(result.error?.message || result.stderr.trim());
  return result.stdout.trim() ? JSON.parse(result.stdout) : null;
}
export function graphql(query, variables = {}) {
  const response = gh(['api', 'graphql', '--input', '-'], { query, variables });
  if (response.errors?.length) throw new Error(JSON.stringify(response.errors));
  return response.data;
}
export function verifyAccount() {
  const account = gh(['api', 'user']);
  if (account.login !== owner) throw new Error(`Wrong GitHub account: ${account.login}`);
  const repo = gh(['repo', 'view', repository, '--json', 'isPrivate,nameWithOwner']);
  if (!repo.isPrivate || repo.nameWithOwner !== repository) throw new Error('Private repository check failed.');
  const project = gh(['project', 'view', projectNumber, '--owner', owner, '--format', 'json']);
  if (project.id !== projectId || project.public !== false || project.owner.login !== owner) throw new Error('Private project identity check failed.');
  return project;
}

if (process.argv[2] === 'inspect') {
  verifyAccount();
  const info = graphql(`query {
    mutation: __type(name:"Mutation") { fields { name } }
    viewInput: __type(name:"CreateProjectV2ViewInput") { inputFields { name type { kind name ofType { name kind } } } }
    updateField: __type(name:"UpdateProjectV2FieldInput") { inputFields { name type { kind name ofType { name kind } } } }
    project: node(id:"${projectId}") { ... on ProjectV2 { views(first:20) { nodes { id name layout } } } }
  }`);
  info.mutation.fields = info.mutation.fields.filter(f => /ProjectV2(View|Field)/.test(f.name));
  info.optionInput = graphql('query { optionInput: __type(name:"ProjectV2SingleSelectFieldOptionInput") { inputFields { name type { kind name ofType { name kind } } } } }').optionInput;
  console.log(JSON.stringify(info, null, 2));
}

if (process.argv[2] === 'view-schema') {
  verifyAccount();
  console.log(JSON.stringify(graphql('query { update: __type(name:"UpdateProjectV2ViewInput") { inputFields { name type { kind name ofType { name kind } } } } configuration: __type(name:"ProjectV2ViewConfigurationInput") { inputFields { name type { kind name ofType { name kind } } } } }'), null, 2));
}

if (process.argv[2] === 'setup') {
  verifyAccount();
  let fields = gh(['project', 'field-list', projectNumber, '--owner', owner, '--format', 'json']).fields;
  const status = fields.find(f => f.name === 'Status');
  const names = ['To do', 'Working', 'Review', 'Validate', 'Done'];
  if (status.options.map(o => o.name).join('|') !== names.join('|')) {
    const items = gh(['project', 'item-list', projectNumber, '--owner', owner, '--format', 'json']);
    if (items.totalCount !== 0) throw new Error('Refusing to replace status options on a populated project.');
    graphql('mutation($input:UpdateProjectV2FieldInput!){updateProjectV2Field(input:$input){projectV2Field{... on ProjectV2SingleSelectField{id name options{id name}}}}}', {
      input: { fieldId: status.id, singleSelectOptions: names.map((name, i) => ({ name, color: ['GRAY', 'BLUE', 'PURPLE', 'ORANGE', 'GREEN'][i], description: ['Ready to choose', 'Someone is working', 'Independent review', 'Check the result and evidence', 'Accepted in its recorded scope'][i] })) }
    });
  }
  for (const [name, options] of [['Area', 'AI workflow,Game validation'], ['Blocked', 'No,Yes']]) {
    if (!fields.some(f => f.name === name)) gh(['project', 'field-create', projectNumber, '--owner', owner, '--name', name, '--data-type', 'SINGLE_SELECT', '--single-select-options', options, '--format', 'json']);
  }
  fields = gh(['project', 'field-list', projectNumber, '--owner', owner, '--format', 'json']).fields;
  const views = graphql('query($id:ID!){node(id:$id){... on ProjectV2{views(first:20){nodes{id name layout}}}}}', { id: projectId }).node.views.nodes;
  const existingView = views.find(v => v.name === 'Work board') || views.find(v => v.name === 'View 1');
  if (existingView) graphql('mutation($input:UpdateProjectV2ViewInput!){updateProjectV2View(input:$input){clientMutationId}}', { input: { viewId: existingView.id, name: 'Work board', layout: 'BOARD_LAYOUT' } });
  else graphql('mutation($input:CreateProjectV2ViewInput!){createProjectV2View(input:$input){clientMutationId}}', { input: { projectId, name: 'Work board', layout: 'BOARD_LAYOUT' } });
  const issueSpecs = [
    { title: 'Deliver the first visible subscription workflow', area: 'AI workflow', status: 'Working', blocked: 'No', body: 'Build the approved local workflow: shared instructions, visible progress in Zed, private tracking, and one read-only handoff demonstration.\n\nCodex is the lead in the current conversation. Gemini Flash drafts the next offline validation procedure; Claude reviews it. Maximum: one Flash invocation and one Claude invocation, without runner retries.\n\nAcceptance: the user can see the stages and saved outputs; both workers acknowledge the same hashed project context; local failure/cancellation/duplicate-run checks pass; no gameplay changes or Unity tests. Implementation is local and uncommitted until a separate publication approval.\n\nGame readiness remains INCOMPLETE. [Saved validation checkpoint](https://github.com/kenzorxuauj/Purrnet-Purrdiction-Technician/blob/fix/readiness-hardening/Documentation/ValidationStatus.md).' },
    { title: 'Diagnose the 87 missing actions in the 30-client checkpoint', area: 'Game validation', status: 'To do', blocked: 'Yes', body: 'Proposed game follow-up, not authorized for execution by the AI migration.\n\nThe saved diagnostic attempted 7,198 legal actions, accepted 7,111, and left 87 absent at the sanitizer boundary. Mean steady CPU was 98.834%, over the 85% budget. Causality has not been established. Matrix and soak remain NOT RUN.\n\nStart with a bounded offline comparison of the existing journals and missing identities, preserving the historical source identity and accepted functional work. Do not rerun Unity, rewrite evidence, or declare production readiness from a model response.\n\nBlocked until migration acceptance and a scoped game-work approval. [Validation evidence and limits](https://github.com/kenzorxuauj/Purrnet-Purrdiction-Technician/blob/fix/readiness-hardening/Documentation/ValidationStatus.md).' }
  ];
  let issues = gh(['issue', 'list', '--repo', repository, '--state', 'all', '--limit', '100', '--json', 'number,title,url,state']);
  const receipts = [];
  for (const spec of issueSpecs) {
    let issue = issues.find(i => i.title === spec.title);
    if (!issue) {
      const created = graphql('mutation($input:CreateIssueInput!){createIssue(input:$input){issue{number title url}}}', { input: { repositoryId: gh(['repo', 'view', repository, '--json', 'id']).id, title: spec.title, body: spec.body } }).createIssue.issue;
      issue = created; issues.push(issue);
    }
    gh(['project', 'item-add', projectNumber, '--owner', owner, '--url', issue.url, '--format', 'json']);
    for (const [field, value] of [['Status', spec.status], ['Area', spec.area], ['Blocked', spec.blocked]]) gh(['project', 'item-edit', projectNumber, '--owner', owner, '--url', issue.url, '--field', field, '--value', value, '--format', 'json']);
    receipts.push(issue);
  }
  const pullRequest = `https://github.com/${repository}/pull/2`;
  gh(['project', 'item-add', projectNumber, '--owner', owner, '--url', pullRequest, '--format', 'json']);
  for (const [field, value] of [['Status', 'Review'], ['Area', 'AI workflow'], ['Blocked', 'No']]) gh(['project', 'item-edit', projectNumber, '--owner', owner, '--url', pullRequest, '--field', field, '--value', value, '--format', 'json']);
  const project = verifyAccount();
  const output = { checkedAt: new Date().toISOString(), project, issues: receipts, fields, views: graphql('query($id:ID!){node(id:$id){... on ProjectV2{views(first:20){nodes{id name layout}}}}}', { id: projectId }).node.views.nodes };
  const file = path.join(process.cwd(), 'Artifacts/AIWorkflow/github-project.json'); fs.mkdirSync(path.dirname(file), { recursive: true }); fs.writeFileSync(file, JSON.stringify(output, null, 2));
  console.log(JSON.stringify({ url: project.url, private: !project.public, issues: receipts, views: output.views }, null, 2));
}
