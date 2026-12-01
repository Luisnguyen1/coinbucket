# CoinBucket Architecture

CoinBucket is a crypto **exchange** (Binance-style spot trading, later custody and fiat) combined with a **market data portal** (CoinMarketCap-style listings, charts, discovery). This document describes how the system is built today and how it is expected to grow. Decisions are recorded in [`docs/adr`](./adr/README.md).

> **Status:** Phase 1 (MVP — Market Data & Listings). Identity and Market modules are implemented. Trading, Wallet, KYC, Notifications and Admin are planned — see the [feature catalog](./backlog/features.md).

---

## 1. System context

```mermaid
flowchart LR
    trader([Visitor / Trader]) -->|HTTPS, WebSocket| cb[CoinBucket Platform]
    staff([Support / Compliance / Ops staff]) -->|HTTPS + 2FA| cb
    algo([Algo traders / Market makers]) -->|REST + WS API, HMAC| cb

    cb -->|prices, metadata| md[(Market data providers<br/>CoinGecko, Binance)]
    cb -.->|planned P2| kyc[(KYC provider<br/>Sumsub / Onfido)]
    cb -.->|planned P2| mail[(Email provider)]
    cb -.->|planned P4| custody[(Custody / MPC provider<br/>or blockchain nodes)]
    cb -.->|planned P4| aml[(AML screening<br/>Chainalysis / Elliptic)]
    cb -.->|planned P4| fiat[(Fiat on-ramp)]
```

## 2. Containers

```mermaid
flowchart TB
    subgraph Browser
        spa[React SPA<br/>Vite · React 19 · TanStack Router/Query<br/>Tailwind + shadcn/ui · lightweight-charts]
    end

    subgraph Host["CoinBucket.Api (ASP.NET Core 10, modular monolith)"]
        direction TB
        api[Minimal API endpoints<br/>/api/*]
        hub[SignalR hub<br/>/hubs/market]
        workers[Background workers<br/>market sync, backfill]
        subgraph Modules
            identity[Identity module]
            market[Market module]
            future[Trading · Wallet · Kyc ·<br/>Notifications · Admin<br/><i>planned</i>]
        end
        api --> Modules
        hub --- market
        workers --> market
    end

    spa -->|REST /api via Vite proxy or ingress| api
    spa <-->|WebSocket| hub

    pg[(PostgreSQL 17 + TimescaleDB<br/>schema per module)]
    redis[(Redis<br/>HybridCache L2 · SignalR backplane ·<br/>locks · rate limits)]
    otel[Aspire Dashboard / OTel backend<br/>logs · traces · metrics]

    Modules --> pg
    Modules --> redis
    hub --> redis
    Host -->|OTLP| otel
    workers -->|HTTPS| providers[(Market data providers)]
```

| Container | Technology | Responsibility |
|---|---|---|
| **SPA** (`frontend/`) | Vite, React 19, TypeScript, TanStack Router + Query, Tailwind v4, shadcn/ui, lightweight-charts, @microsoft/signalr | Public market pages, account pages, (later) trading UI |
| **API host** (`backend/src/Api/CoinBucket.Api`) | ASP.NET Core 10 Minimal APIs, SignalR | Composes all modules, auth, OpenAPI (`/openapi/v1.json`), Scalar (`/scalar`), health (`/health`, `/health/ready`) |
| **PostgreSQL + TimescaleDB** | PG 17, Timescale extension | Relational data (one schema per module), time-series (price ticks, candles) |
| **Redis** | Redis 7 | Distributed cache (HybridCache L2), SignalR backplane, distributed locks, rate limiting |
| **Observability** | Serilog, OpenTelemetry, Aspire Dashboard (dev) | Structured logs, traces, metrics |

## 3. Backend: modular monolith

One deployable process, split into **modules** with hard boundaries enforced by architecture tests. Each module can later be extracted into its own service without rewriting business logic ([ADR-0001](./adr/0001-modular-monolith.md)).

```
backend/
├── CoinBucket.slnx
├── src/
│   ├── Api/CoinBucket.Api/                  # host: Program.cs, composition root, middleware
│   ├── BuildingBlocks/
│   │   ├── CoinBucket.BuildingBlocks.Domain/          # Entity, AggregateRoot, Result, Error, domain events
│   │   ├── CoinBucket.BuildingBlocks.Application/     # ICommand/IQuery + handlers, validation decorator, abstractions
│   │   └── CoinBucket.BuildingBlocks.Infrastructure/  # EF Core helpers, caching, auth, endpoint discovery
│   └── Modules/
│       ├── Identity/
│       │   ├── CoinBucket.Modules.Identity.Domain/
│       │   ├── CoinBucket.Modules.Identity.Application/
│       │   ├── CoinBucket.Modules.Identity.Infrastructure/   # DbContext (schema "identity"), Endpoints/, services
│       │   └── CoinBucket.Modules.Identity.Contracts/        # public surface for other modules
│       └── Market/   (same four projects, schema "market", workers, SignalR publisher)
└── tests/
    ├── CoinBucket.ArchitectureTests/       # NetArchTest boundary rules
    ├── CoinBucket.Modules.*.UnitTests/
    └── CoinBucket.IntegrationTests/        # WebApplicationFactory + Testcontainers (Timescale, Redis)
```

### 3.1 Module map

| Module | Status | Owns | Schema |
|---|---|---|---|
| **Identity** | ✅ implemented | Users (ASP.NET Core Identity), refresh tokens, (P2) 2FA, sessions, API keys | `identity` |
| **Market** | ✅ implemented | Coins, price ticks (hypertable), candles, global stats, watchlists, ingestion workers, ticker hub | `market` |
| **Kyc** | ✅ implemented | KYC applicants, tiers, provider webhooks (simulated provider; ADR-0008), tier limits, review queue, re-verification worker | `kyc` |
| **Audit** | ✅ implemented | Append-only hash-chained audit trail (shared `IAuditLog`), admin search/verify/CSV export, user data export + account closure | `audit` |
| **Notifications** | ✅ implemented | Versioned Liquid email templates, durable email queue + retries, in-app messages, preferences | `notifications` |
| **Admin** | P2 | Back-office RBAC, staff actions (most admin features call other modules' Contracts) | `admin` |
| **Wallet** | P3/P4 | Double-entry ledger, balances, deposits, withdrawals, custody integration | `wallet` |
| **Trading** | P3 | Pairs, orders, matching engine, trades, fees | `trading` |

### 3.2 Dependency rules (enforced by `CoinBucket.ArchitectureTests`)

```mermaid
flowchart LR
    subgraph Module X
        XD[Domain] 
        XA[Application] --> XD
        XI[Infrastructure] --> XA
        XC[Contracts]
    end
    subgraph Module Y
        YA[Application]
        YC[Contracts]
    end
    XA -->|allowed| YC
    XI -->|allowed| YC
    XA -. forbidden .-> YA
    BB[BuildingBlocks] 
    XD --> BBD[BuildingBlocks.Domain]
    XA --> BBA[BuildingBlocks.Application]
    XI --> BBI[BuildingBlocks.Infrastructure]
    Api[CoinBucket.Api] --> XI
```

1. `Domain` depends only on `BuildingBlocks.Domain` (no EF Core, no ASP.NET).
2. `Application` depends on its own `Domain`, `BuildingBlocks.Application` and **other modules' `Contracts` only**.
3. `Infrastructure` implements Application abstractions (EF Core, HTTP clients, Redis, SignalR) and exposes HTTP endpoints from its `Endpoints/` folder.
4. `Contracts` contains integration events, DTOs and interfaces meant for other modules. It has no dependency on the module's internals.
5. Only `CoinBucket.Api` references module `Infrastructure` projects (to register them).
6. A module never reads or writes another module's tables. Cross-module data goes through Contracts (sync query interface) or integration events (async).

### 3.3 Inside a module (CQRS-lite)

We use a small in-house CQRS abstraction instead of MediatR ([ADR-0003](./adr/0003-custom-cqrs-no-mediatr.md)):

- `ICommand<TResult>` / `IQuery<TResult>` records, handled by `ICommandHandler<,>` / `IQueryHandler<,>` returning `Result<T>`.
- Handlers are registered by **Scrutor** assembly scanning; a decorator runs **FluentValidation** validators before command handlers.
- Endpoints implement `IEndpoint` and are discovered automatically; they map `Result` failures to RFC 7807 `ProblemDetails` (validation → 400, not found → 404, conflict → 409, unauthorized → 401/403).
- Read side may use EF Core projections or raw SQL (e.g. Timescale `time_bucket`) directly for performance.

## 4. Request flow

```mermaid
sequenceDiagram
    autonumber
    participant B as Browser (SPA)
    participant E as Endpoint (Minimal API)
    participant V as Validation decorator
    participant H as Query/Command handler
    participant C as HybridCache (memory + Redis)
    participant DB as PostgreSQL/Timescale

    B->>E: GET /api/market/coins?sort=market_cap_desc&page=1
    E->>V: dispatch GetCoinsQuery
    V->>H: (validators pass)
    H->>C: GetOrCreate("coins:...", tags: market)
    alt cache miss
        C->>DB: EF Core projection
        DB-->>C: rows
    end
    C-->>H: PagedResult<CoinSummaryDto>
    H-->>E: Result.Success
    E-->>B: 200 JSON (camelCase)
```

Authentication: JWT bearer access token (15 min) in the `Authorization` header; rotating refresh token in an httpOnly, `SameSite=Strict` cookie scoped to `/api/auth` ([ADR-0004](./adr/0004-jwt-refresh-cookie-auth.md)).

## 5. Data

| Store | Module | Data | Notes |
|---|---|---|---|
| Postgres `identity.*` | Identity | `AspNetUsers` & co., `refresh_tokens` | Refresh tokens stored hashed, family id for reuse detection |
| Postgres `market.coins` | Market | Coin catalog (slug, symbol, rank, supply, market cap, volume, ATH…) | Upserted by external id |
| Timescale `market.price_ticks` | Market | `(coin_id, time, price_usd, volume_24h_usd, market_cap_usd)` | Hypertable on `time`; candles via `time_bucket`; P1 adds continuous aggregates + retention |
| Postgres `market.watchlist_items` | Market | `(user_id, coin_id)` | User id comes from JWT claims, no FK across schemas |
| Redis | all | HybridCache L2 entries (tag-invalidated after each sync), SignalR backplane, (later) locks, rate limits, idempotency keys | Never the source of truth for money |

Each module has its **own `DbContext` and migrations history table** inside its schema. In Development migrations are applied at startup; in staging/production they run as a separate deploy step.

Money and quantities (from P3) use `decimal` in C# and `numeric(38,18)` in Postgres, are serialized as **strings** in trading APIs, and every balance change is a balanced **double-entry ledger** journal ([ADR-0005](./adr/0005-money-and-ledger.md)).

## 6. Real-time flow

```mermaid
sequenceDiagram
    participant W as MarketSyncWorker
    participant P as IMarketDataProvider<br/>(CoinGecko | Simulated)
    participant DB as Timescale
    participant C as HybridCache
    participant H as SignalR hub (+ Redis backplane)
    participant B as Browsers

    loop every MarketData:SyncIntervalSeconds
        W->>P: GetTopCoins(N)
        P-->>W: snapshots
        W->>DB: upsert coins, insert price_ticks
        W->>C: RemoveByTag("market")
        W->>H: Group("tickers:all").TickerUpdated(tickers[]) + Group("ticker:{slug}").TickerUpdated([ticker])
        H-->>B: push to subscribed groups (all instances via Redis)
        B->>B: patch TanStack Query cache
    end
```

- The provider is chosen by `MarketData:Provider` (`CoinGecko` for real data, `Simulated` for offline development and tests).
- With multiple API replicas only one instance should ingest — a Redis lock/leader election is planned (backlog `MKT-005`).
- Later, exchange-generated data (order book depth, trades, user order updates) will use dedicated hubs/streams with sequence numbers so clients can detect gaps and resync (`MDX-001`).

### Ticker groups (RT-002)

`MarketHub` (`/hubs/market[?subscribe=manual]`) uses SignalR groups so clients only receive the tickers they need:

| Group | Receives |
|---|---|
| `tickers:all` | The full ticker batch on every sync (`TickerUpdated(TickerDto[])`) |
| `ticker:{slug}` | A one-element array for that coin (`TickerUpdated([ticker])`) |

- **Backward compatible:** a connection without `subscribe=manual` joins `tickers:all` automatically, so existing clients keep receiving the full batch.
- **Manual mode:** with `?subscribe=manual` the connection joins no group. The client calls `SubscribeTickers(slugs)` / `SubscribeAllTickers()` (and the matching `Unsubscribe*` methods). `GetTickerSnapshot(slugs)` returns the latest known tickers immediately, so the client does not wait for the next sync.
- **Limits:** slugs are lowercased and must match `^[a-z0-9-]{1,100}$` (malformed ones come back in `Rejected`). Max 50 slugs per call, 200 per connection, 20 subscribe calls per 10 seconds per connection. Violations throw `HubException` with `Market.SubscriptionLimitExceeded` or `Market.InvalidSubscription`.
- **Snapshot:** `SignalRTickerPublisher` (singleton) keeps the latest ticker per slug in memory. With several instances only the one running the sync has a snapshot; others return an empty list and clients get data on the next sync.
- **Reconnect:** group membership is lost when the connection id changes, so clients must subscribe again. The hub stays anonymous and no user data goes into groups.
- The older per-coin methods (`SubscribeCoin` / `CoinTickUpdated`, group `coin:{slug}`) are still supported.

## 7. Module communication

| Now (P1–P2) | Later (P3+) |
|---|---|
| **Synchronous:** a module calls another module's public interface defined in its `Contracts` (in-process). | Same, but extracted modules expose the interface over HTTP/gRPC. |
| **Asynchronous:** integration events (records in `Contracts`) published in-process after the transaction commits. | **Transactional outbox** per module (events written in the same DB transaction) + background dispatcher; inbox for idempotent consumers. A broker (RabbitMQ / Kafka) is introduced when a module is extracted. |

Rule: anything involving money **must** go through the outbox once it exists — never "save then publish" without a transactional guarantee.

## 8. Scaling path

1. **Scale out the monolith** horizontally behind a load balancer (stateless API, Redis backplane, leader-elected workers).
2. **Split read traffic:** CDN for static SPA, caching for public market endpoints, Postgres read replicas for heavy queries.
3. **Extract the matching engine** as a dedicated service (single-threaded per pair, in-memory, command log + snapshots — [ADR-0006](./adr/0006-matching-engine-design.md)) when trading launches; the Trading module keeps order validation and settlement orchestration.
4. **Extract Wallet/custody** into an isolated network zone with its own deploy pipeline and stricter access ([ADR-0007](./adr/0007-custody-strategy.md)).
5. Introduce a message broker for cross-service events; keep the outbox pattern.

## 9. Security principles

Building an exchange means building a target. These principles are non-negotiable — see [security.md](./security.md) for the full checklist.

- **Money is exact.** `decimal` / `numeric(38,18)`, never `float`/`double`. Rounding rules explicit per asset.
- **Ledger first.** Balances change only via balanced double-entry journal entries; entries are immutable, corrections are reversals.
- **Idempotency everywhere money moves.** `Idempotency-Key` header / client order ids / provider tx ids; consumers are idempotent.
- **Audit everything sensitive.** Append-only, tamper-evident audit log for security, admin and financial actions.
- **Least privilege.** Per-module DB roles (later), RBAC for staff, scoped API keys, network isolation for custody.
- **Secrets never in the repo.** `dotnet user-secrets` locally, a vault/KMS in deployed environments; private keys only in HSM/MPC custody.
- **Defense in depth on auth.** Short-lived JWTs, rotating refresh tokens with reuse detection, rate limiting, lockout, 2FA (P2), step-up auth for withdrawals.
- **Validate at the edge, enforce in the domain.** FluentValidation for input shape, domain invariants for business rules.
- **Observability without leaking.** No secrets, tokens or full PII in logs; trace ids on every request.
