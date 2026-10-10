# Contributing

## Workflow at a glance

1. **Pick an issue** from the GitHub Project board (*Current iteration* → *Todo*). Assign yourself and move it to **In Progress**.
2. **Branch** from up-to-date `main`:
   ```bash
   git switch main && git pull
   git switch -c feat/123-coin-categories
   ```
3. **Code + test** in small commits (see below).
4. **Open a PR** early as a draft. Fill in the template and include `Closes #123`.
5. **CI green + at least one approval** (two for security- or money-sensitive changes). Then **squash-merge**.
6. Delete the branch. The project automation moves the issue to **Done**.

## Branch naming

```
<type>/<issue-number>-<short-kebab-description>
```

| Type | Use for |
|---|---|
| `feat/` | New features |
| `fix/` | Bug fixes |
| `refactor/` | Code changes without behavior change |
| `chore/` | Tooling, dependencies, CI |
| `docs/` | Documentation and ADRs only |
| `spike/` | Throw-away research (never merged as-is) |

Example: `feat/42-price-alerts`, `fix/57-refresh-token-race`.

## Commit messages — Conventional Commits

```
<type>(<scope>): <imperative summary, ≤ 72 chars>

[optional body: what and why]

[optional footer: Closes #123, BREAKING CHANGE: …]
```

- **Types:** `feat`, `fix`, `refactor`, `perf`, `test`, `docs`, `build`, `ci`, `chore`
- **Scopes:** a module or area, such as `market`, `identity`, `trading`, `wallet`, `buildingblocks`, `api`, `frontend`, `infra`, `deps`
- Examples:
  - `feat(market): add categories endpoint and filter`
  - `fix(identity): revoke token family on refresh reuse`
  - `docs(adr): add 0008 outbox pattern`

The PR title must also follow this format, because it becomes the squash commit message.

## Definition of Done

A feature is done when:

- [ ] Every acceptance criterion in the issue is met
- [ ] Code follows `AGENTS.md` conventions and module boundaries; architecture tests pass
- [ ] Tests are written: unit tests for domain and handlers, integration tests for endpoints and persistence, component tests for non-trivial UI
- [ ] CI is green: build, format, lint, typecheck, tests and CodeQL
- [ ] The API is documented in OpenAPI (summaries, response types, error codes); frontend types are regenerated
- [ ] Migrations are reviewed, backwards compatible and tested against TimescaleDB
- [ ] The security checklist in [security.md](./security.md) is considered; sensitive actions are audited
- [ ] Logs, traces and metrics exist for new background work and external calls
- [ ] Docs are updated (README, architecture, ADR, backlog status)
- [ ] The PR is reviewed and approved, and the feature has been demoed or verified on staging (once staging exists)

## Code review guidelines

**Authors**
- Keep PRs small (under ~400 changed lines when possible). Split refactors from features.
- Explain *why* in the description. Add screenshots for UI changes.
- Self-review the diff before requesting reviewers.

**Reviewers**
- Review within one working day.
- Check correctness, security (authz, validation, secrets), money handling (decimal, idempotency, ledger), boundaries, tests and readability, in that order.
- Prefix comments with intent: `blocking:`, `suggestion:`, `nit:`, `question:`.
- Approve when it is good enough and safe. Perfect is not the bar; follow-ups can be issues.

**Extra scrutiny required** (security champion / tech lead approval) for changes to: authentication and authorization, the Identity module, anything moving balances (Wallet, Trading settlement), the audit log, CI/CD and secrets, `BuildingBlocks`, and architecture tests.

## Working with Claude Code (and other AI agents)

The repo is set up for AI-assisted development:

| File / folder | What it does |
|---|---|
| `AGENTS.md` | Single source of truth for commands, architecture rules and conventions. Read by Claude Code (via `CLAUDE.md`), GitHub Copilot, Cursor and others |
| `CLAUDE.md` | Claude Code entry point. Imports `AGENTS.md` and adds Claude-specific notes |
| `.claude/skills/` | Project skills, such as scaffolding a new module, endpoint, EF migration or frontend feature. Claude loads them automatically when relevant; you can also invoke them by name |
| `.claude/agents/` | Specialized subagents (e.g. code reviewer, security reviewer for money and auth code) |
| `.claude/settings.json` | Shared permissions and hooks (e.g. auto-formatting edited files) |
| `.mcp.json` | MCP servers, e.g. GitHub, so the agent can read issues and open PRs. Needs `GITHUB_PERSONAL_ACCESS_TOKEN` in your environment |

Guidelines:

- **Start from the issue.** Give the agent the issue number or acceptance criteria; ask it to plan first for anything M-sized or larger.
- **You own the result.** Review every AI-generated line as if a new teammate wrote it. Pay special attention to security, money, migrations and tests.
- **Keep `AGENTS.md` current.** When you notice the agent repeating a mistake, fix the convention in `AGENTS.md` or a skill in the same PR.
- **Never paste secrets, production data or customer PII** into prompts.
- Personal preferences go in `CLAUDE.local.md` or `.claude/settings.local.json`. Both are git-ignored, so don't commit them.

## Questions

Open a GitHub Discussion or ask in the team channel. For architecture changes, propose an ADR (see [adr/README.md](./adr/README.md)).
