#!/usr/bin/env node
// Creates the CoinBucket GitHub Project (v2) from docs/backlog/tasks.vi.json:
//   labels, milestones (one per phase), epic issues, task issues (sub-issues of their epic,
//   "blocked by" links for dependencies), project custom fields and their values.
//
// Idempotent: issues are matched by their "[ID]" title prefix, so re-running after a failure
// (e.g. a network drop) only fills in what is missing.
//
// Usage:
//   node scripts/github/create-project-tasks.mjs --repo owner/name            # dry run (default)
//   node scripts/github/create-project-tasks.mjs --repo owner/name --apply    # create everything
// Options: --title "<project title>"  --relink (re-apply sub-issue/blocked-by links for existing issues)
// Requires: gh CLI logged in with scopes repo + project (gh auth refresh -s project).
import { execFileSync } from "node:child_process";
import { readFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../..");
const args = parseArgs(process.argv.slice(2));
const repoArg = args.repo;
if (!repoArg || !repoArg.includes("/")) fail("Missing --repo owner/name");
const [owner, repo] = repoArg.split("/");
const apply = Boolean(args.apply);
const relink = Boolean(args.relink);
const data = JSON.parse(readFileSync(path.join(root, "docs/backlog/tasks.vi.json"), "utf8"));
const projectTitle = args.title ?? data.project.title;

const STATUS_OPTIONS = [
  { name: "Backlog", color: "GRAY", description: "Chưa lên kế hoạch" },
  { name: "Sẵn sàng", color: "BLUE", description: "Có thể bắt đầu" },
  { name: "Đang làm", color: "YELLOW", description: "Đang thực hiện" },
  { name: "Đang review", color: "PURPLE", description: "Đã mở PR, chờ review" },
  { name: "Hoàn thành", color: "GREEN", description: "Đã merge" },
];
const COLORS = ["BLUE", "GREEN", "YELLOW", "ORANGE", "RED", "PINK", "PURPLE", "GRAY"];

const epics = data.epics;
const tasks = topoSort(data.tasks);
const epicById = new Map(epics.map((e) => [e.id, e]));
const phaseById = new Map(data.phases.map((p) => [p.id, p]));

printPlan();
if (!apply) {
  log("\nDry run only. Re-run with --apply to create the project.");
  process.exit(0);
}

// ---------------------------------------------------------------------------------------------
const repoInfo = rest("GET", `repos/${owner}/${repo}`);
ensureLabels();
const milestones = ensureMilestones();
const existing = loadExistingIssues();
const project = ensureProject(repoInfo.node_id);
const fields = ensureFields(project.id);

log(`\n== Epics (${epics.length})`);
for (const epic of epics) {
  const issue = ensureIssue(epic.id, `[${epic.id}] ${epic.title}`, epicBody(epic), epicLabels(epic), milestones[epic.phase]);
  setProjectFields(project.id, issue, {
    Status: "Backlog",
    "Loại": "Epic",
    "Giai đoạn": epic.phase,
    "Ưu tiên": epic.priority,
    Epic: epicOption(epic),
  });
}

log(`\n== Tasks (${tasks.length})`);
for (const [index, task] of tasks.entries()) {
  const epic = epicById.get(task.epicId);
  const title = `[${task.id}] ${task.title}`;
  const issue = ensureIssue(task.id, title, taskBody(task), taskLabels(task), milestones[task.phase]);

  if (issue.created || relink) {
    const parent = existing.get(task.epicId);
    if (parent) tryRest("POST", `repos/${owner}/${repo}/issues/${parent.number}/sub_issues`, { sub_issue_id: issue.id });
    for (const dep of task.dependsOn ?? []) {
      const blocker = existing.get(dep);
      if (blocker) tryRest("POST", `repos/${owner}/${repo}/issues/${issue.number}/dependencies/blocked_by`, { issue_id: blocker.id });
    }
  }

  setProjectFields(project.id, issue, {
    Status: task.phase === "P1" ? "Sẵn sàng" : "Backlog",
    "Loại": "Task",
    "Giai đoạn": task.phase,
    "Ưu tiên": task.priority,
    "Kích thước": task.size,
    "Mảng": task.area,
    "Người phụ trách": task.assignee,
    Epic: epic ? epicOption(epic) : undefined,
    "Ước lượng (ngày)": task.estimateDays,
  });

  if ((index + 1) % 20 === 0) log(`  … ${index + 1}/${tasks.length}`);
}

log(`\nDone. Project: ${project.url}`);
log("Next: open the project and create views (see scripts/github/README.md → 'Views').");

// ---------------------------------------------------------------------------------------------
// Content builders

function taskBody(t) {
  const epic = epicById.get(t.epicId);
  const parent = existing?.get(t.epicId);
  const lines = [
    `> **Epic:** ${parent ? `#${parent.number}` : t.epicId} · **Feature:** \`${t.featureId}\` · **Giai đoạn:** ${phaseById.get(t.phase)?.name ?? t.phase}`,
    `> **Người phụ trách (placeholder):** ${t.assignee} · **Mảng:** ${t.area} · **Module:** ${t.module} · **Ước lượng:** ${t.estimateDays} ngày (${t.size}) · **Ưu tiên:** ${t.priority}`,
    "",
    "## Mô tả",
    t.summary,
    "",
    "## Phạm vi kỹ thuật",
    ...t.scope.map((s) => `- [ ] ${s}`),
  ];
  if (t.files?.length) lines.push("", "## File / thành phần liên quan", ...t.files.map((f) => `- ${codeify(f)}`));
  if (t.apiContract?.trim()) lines.push("", "## API contract", "```", t.apiContract.trim(), "```");
  lines.push("", "## Tiêu chí hoàn thành", ...t.acceptanceCriteria.map((c) => `- [ ] ${c}`));
  if (t.dependsOn?.length) {
    lines.push("", "## Phụ thuộc");
    for (const dep of t.dependsOn) {
      const issue = existing?.get(dep);
      lines.push(issue ? `- #${issue.number}` : `- \`${dep}\``);
    }
  }
  if (t.notes?.trim()) lines.push("", "## Ghi chú", t.notes.trim());
  lines.push(
    "",
    "---",
    `_Epic: ${epic?.title ?? t.epicId}. Quy ước code: xem \`AGENTS.md\`. Definition of Done: xem \`docs/contributing.md\`._`,
    `<!-- task-id: ${t.id} -->`,
  );
  return lines.join("\n");
}

function epicBody(e) {
  const phase = phaseById.get(e.phase);
  const own = tasks.filter((t) => t.epicId === e.id);
  const lines = [`> **Giai đoạn:** ${phase?.name ?? e.phase} · **Ưu tiên:** ${e.priority}`, "", "## Mục tiêu", e.description];
  if (e.done?.length) lines.push("", "## Đã hoàn thành trong base repo", ...e.done.map((d) => `- [x] ${d}`));
  if (own.length) {
    const days = own.reduce((s, t) => s + t.estimateDays, 0);
    lines.push("", "## Task con", `${own.length} task, tổng ước lượng ${round(days)} ngày. Xem danh sách **Sub-issues** bên dưới.`);
  }
  if (e.features?.length) {
    lines.push("", "## Hạng mục dự kiến (sẽ chi tiết hóa thành task sau)", ...e.features.map((f) => `- [ ] ${f}`));
  }
  lines.push("", `<!-- epic-id: ${e.id} -->`);
  return lines.join("\n");
}

function taskLabels(t) {
  return ["type:task", `phase:${t.phase}`, `priority:${t.priority}`, `size:${t.size}`, `area:${t.area.toLowerCase()}`, epicLabel(t.epicId), t.assignee];
}
function epicLabels(e) {
  return ["type:epic", `phase:${e.phase}`, `priority:${e.priority}`, epicLabel(e.id)];
}
function epicLabel(id) {
  return `epic:${id.replace("EPIC-", "")}`;
}
function epicOption(e) {
  return `${e.id.replace("EPIC-", "")} · ${e.title}`.slice(0, 50);
}
function codeify(file) {
  return file.replace(/^([^\s(]+)/, "`$1`");
}
function round(n) {
  return Math.round(n * 10) / 10;
}

// ---------------------------------------------------------------------------------------------
// GitHub operations

function ensureLabels() {
  const wanted = new Map();
  const add = (name, color, description) => wanted.set(name, { name, color, description });
  add("type:task", "0E8A16", "Task kỹ thuật");
  add("type:epic", "5319E7", "Epic (nhóm task)");
  for (const p of data.phases) add(`phase:${p.id}`, "1D76DB", p.name);
  for (const [p, c] of [["P0", "B60205"], ["P1", "D93F0B"], ["P2", "FBCA04"], ["P3", "C2E0C6"]]) add(`priority:${p}`, c, `Ưu tiên ${p}`);
  for (const s of ["XS", "S", "M", "L", "XL"]) add(`size:${s}`, "BFD4F2", `Kích thước ${s}`);
  for (const a of ["backend", "frontend", "devops", "fullstack"]) add(`area:${a}`, "006B75", `Mảng ${a}`);
  for (const e of epics) add(epicLabel(e.id), "D4C5F9", e.title.slice(0, 100));
  for (const m of data.members) add(m, "F9D0C4", "Người phụ trách (placeholder) — thay bằng assignee thật");

  const have = new Set(restPaged(`repos/${owner}/${repo}/labels?per_page=100`).map((l) => l.name));
  const missing = [...wanted.values()].filter((l) => !have.has(l.name));
  log(`== Labels: ${missing.length} to create`);
  for (const label of missing) tryRest("POST", `repos/${owner}/${repo}/labels`, label);
}

function ensureMilestones() {
  const have = restPaged(`repos/${owner}/${repo}/milestones?state=all&per_page=100`);
  const result = {};
  for (const phase of data.phases) {
    let milestone = have.find((m) => m.title === phase.name);
    if (!milestone) milestone = rest("POST", `repos/${owner}/${repo}/milestones`, { title: phase.name, description: phase.description });
    result[phase.id] = milestone.number;
  }
  log(`== Milestones: ${Object.keys(result).length} ready`);
  return result;
}

function loadExistingIssues() {
  const map = new Map();
  for (const issue of restPaged(`repos/${owner}/${repo}/issues?state=all&per_page=100`)) {
    if (issue.pull_request) continue;
    const match = /^\[([A-Z0-9-]+)\]/.exec(issue.title);
    if (match) map.set(match[1], { number: issue.number, id: issue.id, nodeId: issue.node_id });
  }
  log(`== Existing issues with [ID]: ${map.size}`);
  return map;
}

function ensureIssue(id, title, body, labels, milestone) {
  const found = existing.get(id);
  if (found) return { ...found, created: false };
  const issue = rest("POST", `repos/${owner}/${repo}/issues`, { title, body, labels, milestone });
  const record = { number: issue.number, id: issue.id, nodeId: issue.node_id };
  existing.set(id, record);
  log(`  + #${issue.number} ${title}`);
  sleep(800); // stay well below GitHub's content-creation secondary rate limit
  return { ...record, created: true };
}

function ensureProject(repositoryId) {
  const viewer = graphql(`query { viewer { id projectsV2(first: 100) { nodes { id number title url } } } }`).viewer;
  let project = viewer.projectsV2.nodes.find((p) => p.title === projectTitle);
  if (!project) {
    project = graphql(
      `mutation($owner: ID!, $title: String!) { createProjectV2(input: { ownerId: $owner, title: $title }) { projectV2 { id number title url } } }`,
      { owner: viewer.id, title: projectTitle },
    ).createProjectV2.projectV2;
    log(`== Project created: ${project.url}`);
  } else {
    log(`== Project found: ${project.url}`);
  }
  tryGraphql(`mutation($p: ID!, $r: ID!) { linkProjectV2ToRepository(input: { projectId: $p, repositoryId: $r }) { clientMutationId } }`, {
    p: project.id,
    r: repositoryId,
  });
  tryGraphql(
    `mutation($p: ID!, $d: String!, $readme: String!) { updateProjectV2(input: { projectId: $p, shortDescription: $d, readme: $readme }) { clientMutationId } }`,
    { p: project.id, d: data.project.shortDescription, readme: data.project.readme },
  );
  return project;
}

function ensureFields(projectId) {
  const wanted = [
    { name: "Loại", options: ["Epic", "Task"] },
    { name: "Giai đoạn", options: data.phases.map((p) => p.id) },
    { name: "Ưu tiên", options: ["P0", "P1", "P2", "P3"] },
    { name: "Kích thước", options: ["XS", "S", "M", "L", "XL"] },
    { name: "Mảng", options: ["Backend", "Frontend", "DevOps", "Fullstack"] },
    { name: "Người phụ trách", options: data.members },
    { name: "Epic", options: epics.map(epicOption) },
    { name: "Ước lượng (ngày)", number: true },
  ];

  let current = loadFields(projectId);
  for (const field of wanted) {
    const existingField = current.get(field.name);
    if (existingField && !field.number) {
      // Field exists: add any missing options (e.g. a new team member), keeping the existing ones.
      const missing = field.options.filter((name) => !existingField.options.has(name));
      if (missing.length) {
        const names = [...existingField.options.keys(), ...missing];
        tryGraphql(
          `mutation($f: ID!, $o: [ProjectV2SingleSelectFieldOptionInput!]) { updateProjectV2Field(input: { fieldId: $f, singleSelectOptions: $o }) { clientMutationId } }`,
          { f: existingField.id, o: names.map((name, i) => ({ name, color: COLORS[i % COLORS.length], description: "" })) },
        );
        log(`  ~ field ${field.name}: added ${missing.join(", ")}`);
      }
    }
    if (existingField) continue;
    if (field.number) {
      graphql(`mutation($p: ID!, $n: String!) { createProjectV2Field(input: { projectId: $p, dataType: NUMBER, name: $n }) { clientMutationId } }`, {
        p: projectId,
        n: field.name,
      });
    } else {
      graphql(
        `mutation($p: ID!, $n: String!, $o: [ProjectV2SingleSelectFieldOptionInput!]!) {
           createProjectV2Field(input: { projectId: $p, dataType: SINGLE_SELECT, name: $n, singleSelectOptions: $o }) { clientMutationId } }`,
        { p: projectId, n: field.name, o: field.options.map((name, i) => ({ name, color: COLORS[i % COLORS.length], description: "" })) },
      );
    }
    log(`  + field ${field.name}`);
  }

  // Replace the default Status options (Todo / In Progress / Done) with the team workflow.
  current = loadFields(projectId);
  const status = current.get("Status");
  if (status && !STATUS_OPTIONS.every((o) => status.options.has(o.name))) {
    const ok = tryGraphql(
      `mutation($f: ID!, $o: [ProjectV2SingleSelectFieldOptionInput!]) { updateProjectV2Field(input: { fieldId: $f, singleSelectOptions: $o }) { clientMutationId } }`,
      { f: status.id, o: STATUS_OPTIONS },
    );
    log(ok ? "  ~ Status options updated" : "  ! could not update Status options; using existing ones");
    current = loadFields(projectId);
  }
  return current;
}

function loadFields(projectId) {
  const nodes = graphql(
    `query($p: ID!) { node(id: $p) { ... on ProjectV2 { fields(first: 50) { nodes {
        ... on ProjectV2FieldCommon { id name dataType }
        ... on ProjectV2SingleSelectField { options { id name } } } } } } }`,
    { p: projectId },
  ).node.fields.nodes;
  return new Map(nodes.map((f) => [f.name, { id: f.id, dataType: f.dataType, options: new Map((f.options ?? []).map((o) => [o.name, o.id])) }]));
}

function getProjectItemId(projectId, issueNodeId) {
  try {
    return graphql(`mutation($p: ID!, $c: ID!) { addProjectV2ItemById(input: { projectId: $p, contentId: $c }) { item { id } } }`, {
      p: projectId,
      c: issueNodeId,
    }).addProjectV2ItemById.item.id;
  } catch (error) {
    // Already on the board, e.g. added by the "Auto-add sub-issues to project" workflow.
    if (!/already exists/i.test(error.message)) throw error;
    const items = graphql(`query($c: ID!) { node(id: $c) { ... on Issue { projectItems(first: 50) { nodes { id project { id } } } } } }`, {
      c: issueNodeId,
    }).node.projectItems.nodes;
    return items.find((item) => item.project.id === projectId).id;
  }
}

function setProjectFields(projectId, issue, values) {
  const itemId = getProjectItemId(projectId, issue.nodeId);

  const parts = [];
  for (const [name, value] of Object.entries(values)) {
    if (value === undefined || value === null) continue;
    const field = fields.get(name);
    if (!field) continue;
    let valueInput;
    if (field.dataType === "NUMBER") valueInput = `{ number: ${Number(value)} }`;
    else {
      const optionId = field.options.get(String(value)) ?? (name === "Status" ? field.options.get("Todo") : undefined);
      if (!optionId) continue;
      valueInput = `{ singleSelectOptionId: ${JSON.stringify(optionId)} }`;
    }
    parts.push(
      `f${parts.length}: updateProjectV2ItemFieldValue(input: { projectId: ${JSON.stringify(projectId)}, itemId: ${JSON.stringify(itemId)}, fieldId: ${JSON.stringify(field.id)}, value: ${valueInput} }) { clientMutationId }`,
    );
  }
  if (parts.length) graphql(`mutation { ${parts.join("\n")} }`);
}

// ---------------------------------------------------------------------------------------------
// gh helpers

function gh(ghArgs, input) {
  for (let attempt = 1; ; attempt++) {
    try {
      return execFileSync("gh", ghArgs, { input, encoding: "utf8", stdio: ["pipe", "pipe", "pipe"], maxBuffer: 256 * 1024 * 1024 });
    } catch (error) {
      const message = `${error.stdout ?? ""}\n${error.stderr ?? ""}\n${error.message}`;
      const rateLimited = /secondary rate|rate limit|abuse/i.test(message);
      const transient = rateLimited || /timeout|timed out|ECONNRESET|EOF|connection|TLS handshake|HTTP 50[234]/i.test(message);
      if (!transient || attempt >= 8) {
        const err = new Error(message.trim());
        err.status = Number(/HTTP (\d{3})/.exec(message)?.[1] ?? 0);
        throw err;
      }
      const wait = rateLimited ? 60_000 * attempt : 5_000 * attempt;
      log(`    ↻ retry ${attempt} in ${wait / 1000}s (${firstLine(message)})`);
      sleep(wait);
    }
  }
}

function rest(method, apiPath, body) {
  const ghArgs = ["api", "-X", method, apiPath, "-H", "Accept: application/vnd.github+json"];
  const out = body === undefined ? gh(ghArgs) : gh([...ghArgs, "--input", "-"], JSON.stringify(body));
  return out.trim() ? JSON.parse(out) : null;
}

function tryRest(method, apiPath, body) {
  try {
    return rest(method, apiPath, body);
  } catch (error) {
    if (![404, 409, 422].includes(error.status)) log(`    ! ${method} ${apiPath}: ${firstLine(error.message)}`);
    return null;
  }
}

function restPaged(apiPath) {
  const out = gh(["api", "--paginate", "--slurp", apiPath]);
  return JSON.parse(out).flat();
}

function graphql(query, variables = {}) {
  const out = JSON.parse(gh(["api", "graphql", "--input", "-"], JSON.stringify({ query, variables })));
  if (out.errors?.length) throw new Error(out.errors.map((e) => e.message).join("; "));
  return out.data;
}

function tryGraphql(query, variables) {
  try {
    graphql(query, variables);
    return true;
  } catch (error) {
    log(`    ! ${firstLine(error.message)}`);
    return false;
  }
}

// ---------------------------------------------------------------------------------------------
// misc

function topoSort(list) {
  const byId = new Map(list.map((t) => [t.id, t]));
  const visited = new Set();
  const visiting = new Set();
  const out = [];
  const visit = (t) => {
    if (visited.has(t.id) || visiting.has(t.id)) return; // cycles are broken silently
    visiting.add(t.id);
    for (const dep of t.dependsOn ?? []) if (byId.has(dep)) visit(byId.get(dep));
    visiting.delete(t.id);
    visited.add(t.id);
    out.push(t);
  };
  for (const t of list) visit(t);
  return out;
}

function printPlan() {
  log(`Project "${projectTitle}" → ${owner}/${repo}`);
  log(`Epics: ${epics.length}, tasks: ${tasks.length}, members: ${data.members.join(", ")}`);
  for (const phase of data.phases) {
    const own = tasks.filter((t) => t.phase === phase.id);
    if (!own.length) continue;
    const load = data.members.map((m) => `${m}: ${round(own.filter((t) => t.assignee === m).reduce((s, t) => s + t.estimateDays, 0))}d`);
    log(`  ${phase.id}: ${own.length} tasks, ${round(own.reduce((s, t) => s + t.estimateDays, 0))} days — ${load.join(" | ")}`);
  }
  const ids = new Set(tasks.map((t) => t.id));
  const dangling = tasks.flatMap((t) => (t.dependsOn ?? []).filter((d) => !ids.has(d)).map((d) => `${t.id}→${d}`));
  if (dangling.length) log(`  Unresolved dependencies (kept as text): ${dangling.join(", ")}`);
}

function parseArgs(argv) {
  const out = {};
  for (let i = 0; i < argv.length; i++) {
    if (!argv[i].startsWith("--")) continue;
    const key = argv[i].slice(2);
    const next = argv[i + 1];
    if (next && !next.startsWith("--")) {
      out[key] = next;
      i++;
    } else out[key] = true;
  }
  return out;
}

function sleep(ms) {
  Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, ms);
}
function firstLine(text) {
  return String(text).split("\n").map((l) => l.trim()).find(Boolean)?.slice(0, 200) ?? "";
}
function log(message) {
  console.log(message);
}
function fail(message) {
  console.error(message);
  process.exit(1);
}
