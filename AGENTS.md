# AGENTS.md — CoinBucket

Instructions for AI coding agents (Claude Code, Copilot, Cursor, Codex…) and humans. Keep this file short and true; deeper docs live in `docs/`.

## What this is

CoinBucket is a crypto **exchange** (Binance-like) plus a **market data** site (CoinMarketCap-like).
Phase 1 (MVP) is market data and listings. Later phases add KYC, spot trading, wallets and real-money custody. See `docs/backlog/features.md`.
Because real money is coming, **correctness and security beat speed**.

## Stack

- **Backend**: .NET 10, ASP.NET Core Minimal APIs, **modular monolith** (`backend/`)
- **Data**: PostgreSQL 17 + TimescaleDB (price history), Redis (HybridCache L2, SignalR backplane)
- **Frontend**: Vite + React 19 + TypeScript, TanStack Router/Query, Tailwind v4 + shadcn/ui, lightweight-charts, SignalR (`frontend/`)
- **Infra (dev)**: `docker-compose.yml` (Postgres/Timescale, Redis, Aspire Dashboard for OpenTelemetry)

## Commands (run from repo root unless noted)

| Task | Command |
|---|---|
| Start infra | `docker compose up -d` |
| Xem email dev (Mailpit) | http://localhost:8025 |
| Run API (http://localhost:5080, docs at `/scalar`) | `dotnet run --project backend/src/Api/CoinBucket.Api` |
| Run API offline (simulated prices) | `dotnet run --project backend/src/Api/CoinBucket.Api --launch-profile simulated` |
| Build backend | `dotnet build backend/CoinBucket.slnx` |
| Test backend (integration tests need Docker) | `dotnet test backend/CoinBucket.slnx` |
| Unit + architecture tests only | `dotnet test backend/tests/CoinBucket.ArchitectureTests && dotnet test backend/tests/CoinBucket.Modules.Market.UnitTests` |
| Format C# | `dotnet tool restore && dotnet csharpier format backend` |
| Add EF migration | `dotnet ef migrations add <Name> -p backend/src/Modules/<M>/CoinBucket.Modules.<M>.Infrastructure -s backend/src/Api/CoinBucket.Api -c <M>DbContext -o Database/Migrations` |
| Frontend dev (http://localhost:5173) | `cd frontend && npm install && npm run dev` |
| Frontend checks | `cd frontend && npm run lint && npm run typecheck && npm run test && npm run build` |
| Regenerate API types (API must be running) | `cd frontend && npm run gen:api` |

## Backend architecture (must follow)

```
backend/src/
  Api/CoinBucket.Api                 host: composition root only (Program.cs, cross-cutting setup)
  BuildingBlocks/                    shared kernel: Result/Error, CQRS interfaces, IEndpoint, EF helpers
  Modules/<Module>/
    CoinBucket.Modules.<M>.Domain          entities, value objects, domain errors. No EF/ASP.NET.
    CoinBucket.Modules.<M>.Application     use cases: commands/queries + validators + handlers, abstractions
    CoinBucket.Modules.<M>.Infrastructure  EF DbContext (own schema), endpoints, providers, workers, DI
    CoinBucket.Modules.<M>.Contracts       PUBLIC surface: integration events + IXxxApi interfaces
```

Rules (enforced by `backend/tests/CoinBucket.ArchitectureTests`):
1. A module may reference **only the `.Contracts` project** of another module. Never its Domain/Application/Infrastructure.
2. Each module owns **one Postgres schema** (`identity`, `market`, …). No cross-schema joins or foreign keys; reference other modules' entities by id.
3. Domain → nothing. Application → Domain + BuildingBlocks (EF Core LINQ allowed via `I<M>DbContext`; no Npgsql/ASP.NET). Infrastructure → everything in its module.
4. Handlers and endpoints are `internal sealed`.
5. Cross-module communication: call an `IXxxApi` from Contracts (sync reads) or publish an `IIntegrationEvent` via `IEventBus` (async facts).

### Use-case pattern (one file per use case, in Application)

```csharp
public sealed record AddToWatchlistCommand(Guid UserId, string Slug) : ICommand;            // or ICommand<T> / IQuery<T>
internal sealed class AddToWatchlistValidator : AbstractValidator<AddToWatchlistCommand> { } // optional, auto-run
internal sealed class AddToWatchlistHandler(IMarketDbContext db) : ICommandHandler<AddToWatchlistCommand>
{
    public async Task<Result> Handle(AddToWatchlistCommand command, CancellationToken ct) { /* ... */ }
}
```

- Handlers return `Result`/`Result<T>`. Expected failures are `Error`s defined in `<M>Errors` (Domain), with stable codes like `Market.CoinNotFound`. **Do not throw for business failures.**
- Validation = FluentValidation validators. They run automatically through a decorator and return 400 with field errors.
- Handlers and validators are auto-registered (Scrutor). **No MediatR.**
- Endpoints implement `IEndpoint` in `Infrastructure/Endpoints/`, map routes under `api/<module>/...`, and convert results with `result.Match(...)`, which produces RFC 7807 problem details. Always add `.WithName()`, `.WithTags()` and `.Produces*()` for OpenAPI.

### Coding conventions

- C#: file-scoped namespaces, primary constructors, `sealed` by default, `var` when the type is obvious, nullable enabled, **warnings are errors**. Formatting = CSharpier (120 cols).
- Time: inject `TimeProvider`, never `DateTime.Now`. Store `DateTimeOffset` (UTC).
- IDs: `Guid.CreateVersion7()`.
- Money and crypto amounts: `decimal` mapped to `numeric(38,18)`. **Never `double`/`float`** outside provider DTOs. See `docs/adr/0005-money-and-ledger.md`.
- Logging: source-generated `[LoggerMessage]`. Never log secrets, tokens, passwords or full PII.
- Async all the way, and pass `CancellationToken` through.
- DB: snake_case naming (automatic). Read queries use `AsNoTracking()` + projection to DTOs.

### Tests

- Unit tests: `backend/tests/CoinBucket.Modules.<M>.UnitTests` (xUnit v3 + Shouldly + NSubstitute). Test the domain and validators.
- Integration tests: `backend/tests/CoinBucket.IntegrationTests` boots the real API against Testcontainers (TimescaleDB + Redis) with the **Simulated** market provider. Cover every new endpoint: happy path, auth, and one failure.
- Name tests `Method_or_behavior_expected_result`.

## Frontend conventions

See `frontend/README.md`. In short: feature folders under `src/features/<feature>/{api,components,hooks}`, routes in `src/routes` (TanStack file-based), server state only via TanStack Query hooks, UI from `src/components/ui` (shadcn), number formatting via `src/lib/format.ts`. The access token lives **in memory only**; the refresh token is an httpOnly cookie.

## Security rules (non-negotiable)

- Never commit secrets. Use `dotnet user-secrets` locally and env vars or a vault in deployed environments. `appsettings.Development.json` holds **dev-only** values.
- Every non-public endpoint calls `.RequireAuthorization()`. Derive the user id from `IUserContext`, **never from the request body**.
- Validate all input with validators. Use parameterized SQL only (EF LINQ or interpolated `SqlQuery`, never string concatenation).
- Future money-moving operations must be idempotent (idempotency keys), go through the ledger and be audit-logged. See `docs/security.md`.

## Workflow

- Branch `feat/<issue>-<slug>`, Conventional Commits, PR template, CI must be green. See `docs/contributing.md`.
- Architecture decisions go in `docs/adr/` (copy the format). Update `docs/backlog/` when scope changes.
- Before finishing a task: build, run the relevant tests, format, and make sure the architecture tests still pass.
