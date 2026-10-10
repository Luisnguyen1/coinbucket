@AGENTS.md

## Claude Code specifics

- **Skills** (`.claude/skills/`, invoke with `/<name>` or let Claude pick them automatically):
  - `new-module`: scaffold a new backend module (Domain/Application/Infrastructure/Contracts + wiring + arch tests)
  - `new-endpoint`: add a use case end-to-end (command/query, validator, handler, endpoint, tests)
  - `ef-migration`: create and review an EF Core migration for a module (incl. TimescaleDB SQL)
  - `new-frontend-feature`: add a route/feature with Query hooks and components
  - `pick-issue`: take a GitHub issue from the project board → branch → implement → PR
- **Subagents** (`.claude/agents/`): `code-reviewer` (conventions + correctness), `security-reviewer` (exchange-grade security review; use for anything touching auth, money, or user data), `test-writer`.
- **MCP servers** (`.mcp.json`): `github` (issues/PRs/projects; needs `GITHUB_PERSONAL_ACCESS_TOKEN` env var), `context7` (up-to-date library docs: add "use context7" when you need current API docs for .NET/React libraries), `playwright` (drive the browser to verify UI changes).
- A PostToolUse hook formats edited files automatically (CSharpier for `.cs`, Prettier for frontend files). Don't run formatters by hand after every edit.
- Prefer the dedicated commands in AGENTS.md over ad-hoc scripts. Integration tests need Docker running. If Docker is unavailable, run the unit and architecture tests and say that you did.
