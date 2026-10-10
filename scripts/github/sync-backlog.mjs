#!/usr/bin/env node
// Sync docs/backlog/backlog.json to GitHub: labels, milestones, epic + feature issues,
// optional sub-issue links and GitHub Project (v2) items/fields.
//
// Usage:
//   node scripts/github/sync-backlog.mjs --repo owner/name                 # dry run (default)
//   node scripts/github/sync-backlog.mjs --repo owner/name --apply         # really create
//   node scripts/github/sync-backlog.mjs --repo owner/name --apply --phase P1 --project 1 --owner owner
//
// Requires: Node 18+, GitHub CLI (`gh`) authenticated. Projects need the `project` scope:
//   gh auth refresh -s project
// Idempotent: issues are matched by their "[ID]" title prefix and never duplicated.

import { spawnSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const HELP = `
sync-backlog — push docs/backlog/backlog.json to GitHub issues / Projects

Options:
  --repo <owner/name>     Target repository (required)
  --apply                 Perform changes. Without it the script is a dry run.
  --dry-run               Explicit dry run (default)
  --phase <P1[,P2]>       Only sync the given phase(s)
  --project <number>      Add issues to this GitHub Project (v2) and set fields
  --owner <login>         Project owner (user or org). Defaults to the repo owner
  --file <path>           Backlog JSON (default: docs/backlog/backlog.json)
  --skip-done             Do not create issues for features already done in the base repo
                          (by default they are created and closed as completed)
  --no-sub-issues         Do not link features as sub-issues of their epic
  --delay <ms>            Pause between mutating calls (default 800) to respect rate limits
  -h, --help              Show this help
`;

// ---------- args ----------
function parseArgs(argv) {
  const a = { apply: false, subIssues: true, skipDone: false, delay: 800 };
  for (let i = 0; i < argv.length; i++) {
    const k = argv[i];
    const next = () => {
      const v = argv[++i];
      if (v === undefined || v.startsWith('--')) fail(`Missing value for ${k}`);
      return v;
    };
    switch (k) {
      case '--repo': a.repo = next(); break;
      case '--apply': a.apply = true; break;
      case '--dry-run': a.apply = false; break;
      case '--phase': a.phases = next().split(',').map((s) => s.trim().toUpperCase()); break;
      case '--project': a.project = next(); break;
      case '--owner': a.owner = next(); break;
      case '--file': a.file = next(); break;
      case '--skip-done': a.skipDone = true; break;
      case '--no-sub-issues': a.subIssues = false; break;
      case '--delay': a.delay = Number(next()); break;
      case '-h': case '--help': console.log(HELP); process.exit(0);
      default: fail(`Unknown argument: ${k}\n${HELP}`);
    }
  }
  if (!a.repo || !/^[\w.-]+\/[\w.-]+$/.test(a.repo)) fail(`--repo owner/name is required\n${HELP}`);
  a.owner ??= a.repo.split('/')[0];
  return a;
}

function fail(msg) {
  console.error(`✖ ${msg}`);
  process.exit(1);
}

const args = parseArgs(process.argv.slice(2));
const DRY = !args.apply;
const here = dirname(fileURLToPath(import.meta.url));
const backlogPath = resolve(args.file ?? resolve(here, '../../docs/backlog/backlog.json'));
const backlog = JSON.parse(readFileSync(backlogPath, 'utf8'));

const stats = { labels: 0, milestones: 0, epicsCreated: 0, featuresCreated: 0, skipped: 0, closed: 0, subIssues: 0, projectItems: 0, warnings: 0 };
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const warn = (m) => { stats.warnings++; console.warn(`  ⚠ ${m}`); };

// ---------- gh helpers ----------
function gh(argv, { input, allowFail = false } = {}) {
  const res = spawnSync('gh', argv, { encoding: 'utf8', input, maxBuffer: 64 * 1024 * 1024 });
  if (res.error) {
    if (allowFail) return { ok: false, out: '', err: res.error.message };
    fail(`Could not run gh: ${res.error.message}. Is the GitHub CLI installed and on PATH?`);
  }
  const ok = res.status === 0;
  if (!ok && !allowFail) fail(`gh ${argv.join(' ')}\n${res.stderr}`);
  return { ok, out: (res.stdout ?? '').trim(), err: (res.stderr ?? '').trim() };
}

/** Run a mutating gh command, or just print it in dry-run mode. */
async function ghWrite(argv, opts = {}) {
  if (DRY) {
    console.log(`  [dry-run] gh ${argv.map((x) => (/\s/.test(x) ? JSON.stringify(x) : x)).join(' ')}`);
    return { ok: true, out: '', dry: true };
  }
  const r = gh(argv, opts);
  if (args.delay) await sleep(args.delay);
  return r;
}

const ghJson = (argv, opts) => {
  const r = gh(argv, { ...opts, allowFail: true });
  if (!r.ok) return null;
  try { return JSON.parse(r.out || 'null'); } catch { return null; }
};

// ---------- model ----------
const phases = backlog.phases.filter((p) => !args.phases || args.phases.includes(p.id));
if (phases.length === 0) fail(`No phases match ${args.phases}`);
const featureIndex = new Map(); // id -> { feature, epic, phase }
for (const p of backlog.phases) for (const e of p.epics) for (const f of e.features) featureIndex.set(f.id, { feature: f, epic: e, phase: p });

const COLORS = {
  'type:epic': '3E1F79', 'type:feature': '1D76DB', 'type:bug': 'D73A4A', 'type:adr': '5319E7',
  'needs-triage': 'FBCA04', security: 'B60205', dependencies: '0366D6',
  phase: 'C5DEF5', epic: 'D4C5F9', area: 'BFD4F2',
  'size:XS': 'E6F4EA', 'size:S': 'C2E0C6', 'size:M': 'FEF2C0', 'size:L': 'FAD8C7', 'size:XL': 'F9C0C0',
  'priority:P0': 'B60205', 'priority:P1': 'D93F0B', 'priority:P2': 'FBCA04', 'priority:P3': 'EDEDED',
};
const colorFor = (name) => COLORS[name] ?? COLORS[name.split(':')[0]] ?? 'EDEDED';

function collectLabels() {
  const labels = new Map();
  const add = (name, description) => { if (!labels.has(name)) labels.set(name, description); };
  add('type:epic', 'Epic grouping several features');
  add('type:feature', 'Feature / user story');
  // Labels used by issue templates, PR flow and Dependabot.
  add('type:bug', 'Something is broken');
  add('type:adr', 'Architecture decision record');
  add('needs-triage', 'Awaiting triage');
  add('security', 'Security-sensitive change or issue');
  add('dependencies', 'Dependency updates');
  for (const p of phases) {
    add(`phase:${p.id}`, p.name);
    for (const e of p.epics) {
      add(`epic:${e.key}`, e.title);
      for (const f of e.features) for (const l of f.labels) add(l, describeLabel(l));
    }
  }
  return labels;
}
function describeLabel(l) {
  const [k, v] = l.split(':');
  return { size: `Size ${v}`, priority: `Priority ${v}`, area: `Area: ${v}` }[k] ?? l;
}

const idOf = (title) => /^\[([A-Z]+-[A-Z0-9]+)\]/.exec(title)?.[1];

// ---------- steps ----------
function loadExistingIssues() {
  const list = ghJson(['issue', 'list', '--repo', args.repo, '--state', 'all', '--limit', '2000', '--json', 'number,title,url,state']);
  if (list === null) {
    if (DRY) { warn(`Could not read issues from ${args.repo} (repo missing or gh offline) — dry run assumes none exist.`); return new Map(); }
    fail(`Could not list issues in ${args.repo}. Does the repo exist and do you have access?`);
  }
  const map = new Map();
  for (const i of list) { const id = idOf(i.title); if (id) map.set(id, i); }
  return map;
}

async function syncLabels() {
  console.log('\n▸ Labels');
  for (const [name, description] of collectLabels()) {
    await ghWrite(['label', 'create', name, '--repo', args.repo, '--color', colorFor(name), '--description', description.slice(0, 100), '--force']);
    stats.labels++;
  }
  console.log(`  ${stats.labels} labels ensured`);
}

async function syncMilestones() {
  console.log('\n▸ Milestones');
  const existing = DRY ? [] : ghJson(['api', `repos/${args.repo}/milestones?state=all&per_page=100`]) ?? [];
  const map = new Map(existing.map((m) => [m.title, m]));
  for (const p of phases) {
    const title = milestoneTitle(p);
    if (map.has(title)) { console.log(`  = ${title}`); continue; }
    await ghWrite(['api', `repos/${args.repo}/milestones`, '-X', 'POST', '-f', `title=${title}`, '-f', `description=${p.goal}`]);
    stats.milestones++;
  }
}
const milestoneTitle = (p) => `${p.id} — ${p.name}`;

function epicBody(phase, epic, childLines) {
  return [
    `> **Epic** · Phase **${phase.id} — ${phase.name}**`,
    '',
    epic.description,
    '',
    '## Features',
    '',
    ...childLines,
    '',
    `Source: \`docs/backlog/features.md\` (${epic.id})`,
    '',
    `<!-- backlog-id: ${epic.id} -->`,
  ].join('\n');
}

function featureBody(phase, epic, f, epicRef, issueById) {
  const dep = (id) => {
    const i = issueById.get(id);
    const t = featureIndex.get(id)?.feature.title ?? '';
    return i?.number ? `- #${i.number} ${id}` : `- ${id} ${t}`;
  };
  return [
    `| Phase | Epic | Size | Priority | Area |`,
    `|---|---|---|---|---|`,
    `| ${phase.id} | ${epicRef} | ${f.size} | ${f.priority} | ${f.area} |`,
    '',
    '## Description',
    '',
    f.description,
    '',
    '## Acceptance criteria',
    '',
    ...f.acceptanceCriteria.map((c) => `- [${f.status === 'done' ? 'x' : ' '}] ${c}`),
    '',
    '## Dependencies',
    '',
    ...(f.dependsOn.length ? f.dependsOn.map(dep) : ['_None_']),
    '',
    '## Definition of Done',
    '',
    '- [ ] Code + tests merged (unit/integration as appropriate, architecture tests green)',
    '- [ ] API documented in OpenAPI; frontend types regenerated if contracts changed',
    '- [ ] Security implications reviewed (authz, input validation, secrets, audit)',
    '- [ ] Docs / ADR updated if behaviour or architecture changed',
    '',
    `<!-- backlog-id: ${f.id} -->`,
  ].join('\n');
}

const issueNumberFromUrl = (url) => Number(/\/issues\/(\d+)/.exec(url)?.[1]);

async function createIssue(title, body, labels, milestone) {
  const argv = ['issue', 'create', '--repo', args.repo, '--title', title, '--body-file', '-', '--milestone', milestone];
  for (const l of labels) argv.push('--label', l);
  const r = await ghWrite(argv, { input: body });
  if (r.dry) return { number: undefined, url: undefined, title, dry: true };
  const url = r.out.split('\n').pop();
  return { number: issueNumberFromUrl(url), url, title, state: 'OPEN' };
}

async function linkSubIssue(parent, child) {
  if (!args.subIssues || !parent || !child) return;
  if (DRY) { console.log(`  [dry-run] link ${child.title.split(']')[0]}] as sub-issue of ${parent.title.split(']')[0]}]`); return; }
  if (!parent.number || !child.number) return;
  const childId = ghJson(['api', `repos/${args.repo}/issues/${child.number}`, '--jq', '{id: .id}'])?.id;
  if (!childId) return warn(`Could not resolve id for #${child.number}`);
  const r = gh(['api', `repos/${args.repo}/issues/${parent.number}/sub_issues`, '-X', 'POST', '-F', `sub_issue_id=${childId}`], { allowFail: true });
  if (r.ok) stats.subIssues++;
  else if (!/already|duplicate/i.test(r.err)) warn(`Sub-issue link #${parent.number} ← #${child.number} failed: ${r.err.split('\n')[0]}`);
}

// ---------- project v2 ----------
let project = null;
function loadProject() {
  if (!args.project) return null;
  console.log(`\n▸ Project ${args.owner}#${args.project}`);
  const view = ghJson(['project', 'view', args.project, '--owner', args.owner, '--format', 'json']);
  const fields = ghJson(['project', 'field-list', args.project, '--owner', args.owner, '--format', 'json', '--limit', '100']);
  if (!view || !fields) {
    if (DRY) { warn('Could not read the project (missing or no `project` scope) — dry run continues without field mapping.'); return { id: null, fields: new Map() }; }
    fail('Could not read the project. Run `gh auth refresh -s project` and check --project/--owner.');
  }
  const map = new Map(fields.fields.map((f) => [f.name.toLowerCase(), f]));
  console.log(`  "${view.title}" — fields: ${[...map.values()].map((f) => f.name).join(', ')}`);
  return { id: view.id, fields: map };
}

async function addToProject(issue, values) {
  if (!project) return;
  if (DRY) { console.log(`  [dry-run] add ${issue.title.split(']')[0]}] to project, set ${Object.entries(values).map(([k, v]) => `${k}=${v}`).join(', ')}`); stats.projectItems++; return; }
  if (!issue.url) return;
  const item = ghJson(['project', 'item-add', args.project, '--owner', args.owner, '--url', issue.url, '--format', 'json']);
  if (!item?.id) return warn(`Could not add ${issue.url} to project`);
  stats.projectItems++;
  for (const [name, value] of Object.entries(values)) {
    const field = project.fields.get(name.toLowerCase());
    if (!field || value == null) continue;
    const base = ['project', 'item-edit', '--id', item.id, '--project-id', project.id, '--field-id', field.id];
    if (field.options) {
      const v = String(value).toLowerCase();
      const opt = field.options.find((o) => o.name.toLowerCase() === v) ?? field.options.find((o) => o.name.toLowerCase().startsWith(v));
      if (!opt) { warn(`No option "${value}" in project field ${field.name}`); continue; }
      gh([...base, '--single-select-option-id', opt.id], { allowFail: true });
    } else if (field.type === 'ProjectV2Field' || field.type === undefined) {
      gh([...base, '--text', String(value)], { allowFail: true });
    }
  }
  if (args.delay) await sleep(args.delay / 2);
}

// ---------- main ----------
async function main() {
  console.log(`CoinBucket backlog sync → ${args.repo} ${DRY ? '(DRY RUN — nothing will be changed; pass --apply to execute)' : '(APPLY)'}`);
  console.log(`Backlog: ${backlogPath}`);
  console.log(`Phases: ${phases.map((p) => p.id).join(', ')}${args.skipDone ? ' · skipping done features' : ''}`);

  if (!DRY && !gh(['auth', 'status'], { allowFail: true }).ok) fail('gh is not authenticated. Run `gh auth login`.');

  const existing = loadExistingIssues();
  project = loadProject();
  await syncLabels();
  await syncMilestones();

  for (const phase of phases) {
    const milestone = milestoneTitle(phase);
    for (const epic of phase.epics) {
      console.log(`\n▸ ${epic.id} · ${epic.title}`);
      const epicTitle = `[${epic.id}] ${epic.title}`;
      let epicIssue = existing.get(epic.id);
      if (epicIssue) { console.log(`  = exists #${epicIssue.number} ${epicTitle}`); stats.skipped++; }
      else {
        epicIssue = await createIssue(epicTitle, epicBody(phase, epic, epic.features.map((f) => `- [ ] ${f.id} ${f.title}`)), ['type:epic', `phase:${phase.id}`, `epic:${epic.key}`], milestone);
        existing.set(epic.id, epicIssue);
        stats.epicsCreated++;
      }
      await addToProject(epicIssue, { Phase: phase.id, Epic: epic.title, Status: 'Todo' });

      const children = [];
      let createdChild = false;
      for (const f of epic.features) {
        if (args.skipDone && f.status === 'done') continue;
        const title = `[${f.id}] ${f.title}`;
        let issue = existing.get(f.id);
        if (issue) { console.log(`  = exists #${issue.number} ${title}`); stats.skipped++; }
        else {
          const epicRef = epicIssue.number ? `#${epicIssue.number}` : epic.id;
          issue = await createIssue(title, featureBody(phase, epic, f, epicRef, existing), f.labels, milestone);
          existing.set(f.id, issue);
          stats.featuresCreated++;
          createdChild = true;
          await linkSubIssue(epicIssue, issue);
          if (f.status === 'done') {
            await ghWrite(['issue', 'close', String(issue.number ?? `<${f.id}>`), '--repo', args.repo, '--reason', 'completed', '--comment', 'Implemented in the base repository scaffold.']);
            issue.state = 'CLOSED';
            stats.closed++;
          }
        }
        children.push({ f, issue });
        await addToProject(issue, { Phase: phase.id, Priority: f.priority, Size: f.size, Epic: epic.title, Status: f.status === 'done' ? 'Done' : 'Todo' });
      }

      // Refresh the epic's task list with real issue numbers.
      if (createdChild && epicIssue.number && !DRY) {
        const lines = children.map(({ f, issue }) => `- [${issue.state === 'CLOSED' || f.status === 'done' ? 'x' : ' '}] ${issue.number ? `#${issue.number}` : f.id} ${f.title}`);
        await ghWrite(['issue', 'edit', String(epicIssue.number), '--repo', args.repo, '--body-file', '-'], { input: epicBody(phase, epic, lines) });
      }
    }
  }

  console.log('\n──────── Summary ────────');
  console.log(`Mode:              ${DRY ? 'dry run' : 'applied'}`);
  console.log(`Labels ensured:    ${stats.labels}`);
  console.log(`Milestones new:    ${stats.milestones}`);
  console.log(`Epics created:     ${stats.epicsCreated}`);
  console.log(`Features created:  ${stats.featuresCreated} (closed as done: ${stats.closed})`);
  console.log(`Already existed:   ${stats.skipped}`);
  if (!DRY) console.log(`Sub-issue links:   ${stats.subIssues}`);
  if (project) console.log(`Project items:     ${stats.projectItems}`);
  console.log(`Warnings:          ${stats.warnings}`);
  if (DRY) console.log('\nRe-run with --apply to make these changes.');
}

main().catch((e) => fail(e.stack ?? String(e)));
