# CoinBucket

A crypto exchange (Binance-like) and market data platform (CoinMarketCap-like).
**Backend:** C# / .NET 10 modular monolith · **Frontend:** React 19 + TypeScript · **Data:** PostgreSQL + TimescaleDB, Redis.

> Status: **Phase 1, MVP market data**. Coin listings, live prices, charts, watchlist and accounts are in place. Trading, wallets and KYC follow in later phases (see [backlog](docs/backlog/features.md)).

## Quick start

Prerequisites: [.NET 10 SDK](https://dotnet.microsoft.com/download), Node 22+, Docker.

```bash
docker compose up -d                                    # Postgres/Timescale, Redis, Aspire Dashboard
dotnet run --project backend/src/Api/CoinBucket.Api     # API on http://localhost:5080 (docs: /scalar)
cd frontend && npm install && npm run dev               # Web on http://localhost:5173
```

- No internet or CoinGecko rate-limited? Run the API with simulated prices: `dotnet run --project backend/src/Api/CoinBucket.Api --launch-profile simulated`
- Logs, traces and metrics: http://localhost:18888 (Aspire Dashboard)
- Health: http://localhost:5080/health and `/health/ready`

More detail: [docs/getting-started.md](docs/getting-started.md).

## What's in the box

| Area | Included |
|---|---|
| Market data | CoinGecko and simulated providers, background sync, TimescaleDB price ticks, OHLC candles (`time_bucket`), global stats, live tickers over SignalR |
| API | Minimal APIs, OpenAPI + Scalar, RFC 7807 errors, validation, rate limiting, health checks, Redis HybridCache |
| Accounts | Register, login, JWT access token + rotating httpOnly refresh cookie with reuse detection, lockout, `/me` |
| Watchlist | Per-user watchlist (auth required) |
| Frontend | Markets table with live updates, coin page with candlestick chart, auth pages, watchlist, dark/light theme |
| Quality | Architecture tests (module boundaries), unit tests, Testcontainers integration tests, Vitest, ESLint/Prettier/CSharpier, CI + CodeQL, Dependabot |
| AI tooling | `AGENTS.md`/`CLAUDE.md`, Claude Code skills, subagents, MCP (GitHub, Context7, Playwright), auto-format hook |

## Repository layout

```
backend/                 .NET solution (CoinBucket.slnx)
  src/Api/               host / composition root
  src/BuildingBlocks/    shared kernel (Result, CQRS, endpoints, EF helpers)
  src/Modules/<M>/       Domain · Application · Infrastructure · Contracts per module (Identity, Market)
  tests/                 architecture, unit, integration tests
frontend/                Vite + React app
docs/                    architecture, ADRs, backlog, guides
scripts/github/          backlog → GitHub issues/project sync
.claude/                 Claude Code skills, agents, hooks, settings
.github/                 CI, CodeQL, templates, Dependabot
```

## Docs

- [Capstone overview](docs/capstone-overview.md) (báo cáo tổng quan đồ án: tra cứu phi lưu ký + AI grounded) · [Agent orchestration](docs/agent-orchestration.md) (MiniMax M4 orchestrator + Muse Ember implementer, chạy xuyên đêm bằng `/overnight`) · [Overnight progress](docs/overnight-progress.md)
- [Architecture](docs/architecture.md) · [ADRs](docs/adr/README.md) · [Security](docs/security.md)
- [Contributing](docs/contributing.md) (branching, commits, Definition of Done)
- [Feature backlog](docs/backlog/features.md) and [GitHub Project setup](scripts/github/create-project.md)
- [AGENTS.md](AGENTS.md): conventions for humans and AI agents

## AI-assisted development (Claude Code)

The repo ships with shared Claude Code config, so every teammate gets the same setup:

1. Install Claude Code and open the repo: `claude`
2. GitHub MCP: create a fine-grained PAT (repo: issues, pull requests, contents read; projects) and export it:
   - macOS/Linux: `export GITHUB_PERSONAL_ACCESS_TOKEN=...`
   - Windows (PowerShell): `[Environment]::SetEnvironmentVariable("GITHUB_PERSONAL_ACCESS_TOKEN", "...", "User")`
3. Approve the project MCP servers when prompted (`/mcp` shows their status).
   On native Windows, if the Playwright server fails to start, add a local override: `claude mcp add playwright -s local -- cmd /c npx -y @playwright/mcp@latest`
4. Try `/pick-issue 12`, `/new-endpoint`, or ask "review my changes with the code-reviewer agent".

Personal overrides go in `.claude/settings.local.json` and `CLAUDE.local.md`; both are git-ignored.
