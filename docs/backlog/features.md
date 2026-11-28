# CoinBucket — Feature Catalog

> Source of truth for the product backlog. Keep in sync with [`backlog.json`](./backlog.json) (machine-readable, used by `scripts/github/sync-backlog.mjs`).
> Status: ✅ = already implemented in the base repo, ⬜ = to do.

## Summary

| Phase | Name | Epics | Features | Done |
|---|---|---|---|---|
| P1 | MVP — Market Data & Listings | 8 | 43 | 17 |
| P2 | Accounts Security & KYC | 5 | 20 | 0 |
| P3 | Spot Exchange | 6 | 26 | 0 |
| P4 | Wallets, Real Money & Compliance | 5 | 22 | 0 |
| P5 | Growth & New Products | 2 | 10 | 0 |
| **Total** | | **26** | **121** | **17** |

Legend — **Size**: XS (<½ day) · S (1–2 days) · M (3–5 days) · L (1–2 weeks) · XL (> 2 weeks, split before starting). **Priority** (within its phase): P0 must-have · P1 should-have · P2 could-have · P3 later.

## Contents

- [P1 — MVP — Market Data & Listings](#p1--mvp--market-data--listings)
  - EPIC-FND · Foundation & Developer Experience
  - EPIC-OBS · Observability
  - EPIC-MKT · Market Data Ingestion
  - EPIC-LST · Listings & Discovery
  - EPIC-DTL · Coin Detail & Charts
  - EPIC-RT · Real-time Updates
  - EPIC-WCH · Watchlist
  - EPIC-ACC · Basic Accounts
- [P2 — Accounts Security & KYC](#p2--accounts-security--kyc)
  - EPIC-SEC · Account Security
  - EPIC-KYC · KYC & Limits
  - EPIC-AUD · Audit & Data Protection
  - EPIC-NTF · Notifications
  - EPIC-ADM · Admin Portal Foundation
- [P3 — Spot Exchange](#p3--spot-exchange)
  - EPIC-LED · Ledger & Balances
  - EPIC-TRD · Spot Trading Engine
  - EPIC-MDX · Exchange Market Data
  - EPIC-TUI · Trading UI
  - EPIC-API · Public Trading API
  - EPIC-ADX · Exchange Operations
- [P4 — Wallets, Real Money & Compliance](#p4--wallets-real-money--compliance)
  - EPIC-CUS · Custody & On-chain Wallets
  - EPIC-RCN · Reconciliation & Reserves
  - EPIC-AML · AML & Regulatory Compliance
  - EPIC-FIA · Fiat Rails
  - EPIC-OPS · Production Readiness
- [P5 — Growth & New Products](#p5--growth--new-products)
  - EPIC-GRW · Engagement
  - EPIC-PRD · New Financial Products

---

## P1 — MVP — Market Data & Listings

**Goal:** A public CoinMarketCap-style site with live prices, charts, discovery and a personal watchlist, running on staging.

### EPIC-FND · Foundation & Developer Experience

Repository, local environment, CI/CD and engineering guardrails every other epic builds on.

| ID | Feature | Area | Size | Priority | Status | Depends on |
|---|---|---|---|---|---|---|
| FND-001 | Monorepo scaffold (backend modular monolith + React frontend) | Full-stack | L | P0 | ✅ | — |
| FND-002 | Docker Compose dev environment | DevOps | S | P0 | ✅ | — |
| FND-003 | CI pipeline (build, format, lint, test) | DevOps | M | P0 | ✅ | FND-001 |
| FND-004 | Architecture tests for module boundaries | Backend | S | P0 | ✅ | FND-001 |
| FND-005 | AI coding agent setup (AGENTS.md, Claude Code skills/agents, MCP) | Docs | S | P1 | ✅ | — |
| FND-006 | OpenAPI document + Scalar UI + health checks | Backend | S | P0 | ✅ | FND-001 |
| FND-007 | Typed frontend API client generated from OpenAPI | Frontend | S | P1 | ⬜ | FND-006 |
| FND-008 | Staging environment & continuous deployment | DevOps | L | P0 | ⬜ | FND-003 |

#### FND-001 — Monorepo scaffold (backend modular monolith + React frontend) ✅

Base repository with .NET 10 modular monolith (BuildingBlocks + Identity + Market modules) and Vite/React 19 frontend.

Acceptance criteria:
- [x] `dotnet build backend/CoinBucket.slnx` and `npm run build` in frontend succeed
- [x] Module layout Domain/Application/Infrastructure/Contracts is in place
- [x] Central package management and shared build props configured

#### FND-002 — Docker Compose dev environment ✅

TimescaleDB (PG17), Redis and Aspire Dashboard runnable with a single `docker compose up -d`.

Acceptance criteria:
- [x] All services start healthy with one command
- [x] Ports and credentials documented in getting-started
- [x] Data persisted in named volumes

#### FND-003 — CI pipeline (build, format, lint, test) ✅

GitHub Actions workflow running backend and frontend checks on every PR, plus CodeQL.

Acceptance criteria:
- [x] Backend: restore, build, CSharpier check, tests (incl. Testcontainers)
- [x] Frontend: lint, format check, typecheck, test, build
- [x] CodeQL scans C# and TypeScript

#### FND-004 — Architecture tests for module boundaries ✅

NetArchTest rules preventing modules from referencing each other except through Contracts, and enforcing layer direction.

Acceptance criteria:
- [x] Domain has no dependency on Application/Infrastructure
- [x] Module A cannot reference Module B except B.Contracts
- [x] Tests run in CI

#### FND-005 — AI coding agent setup (AGENTS.md, Claude Code skills/agents, MCP) ✅

AGENTS.md, CLAUDE.md, project skills, subagents, hooks and GitHub MCP configuration for consistent AI-assisted development.

Acceptance criteria:
- [x] AGENTS.md documents commands, architecture rules and conventions
- [x] Skills exist for module, endpoint, migration and frontend feature scaffolding
- [x] .mcp.json configures GitHub MCP via env token

#### FND-006 — OpenAPI document + Scalar UI + health checks ✅

Built-in OpenAPI at /openapi/v1.json, Scalar reference UI at /scalar, liveness/readiness health endpoints.

Acceptance criteria:
- [x] /scalar lists all endpoints with schemas
- [x] /health and /health/ready report Postgres and Redis status

#### FND-007 — Typed frontend API client generated from OpenAPI

Generate TypeScript types/client from the backend OpenAPI document so frontend and backend contracts never drift.

Acceptance criteria:
- [ ] `npm run gen:api` regenerates types from the OpenAPI document
- [ ] CI fails if generated client is out of date
- [ ] Existing hand-written API calls migrated

#### FND-008 — Staging environment & continuous deployment

Containerize API and frontend, provision a staging environment (managed Postgres+Timescale, Redis), deploy on merge to main with migrations and secrets from a vault.

Acceptance criteria:
- [ ] Dockerfiles for API and frontend (multi-stage, non-root)
- [ ] Merge to main deploys to staging automatically
- [ ] Secrets come from a secret store, never from the repo
- [ ] DB migrations run as a separate, gated deploy step

### EPIC-OBS · Observability

Logs, traces, metrics and alerts so we can operate the platform with confidence.

| ID | Feature | Area | Size | Priority | Status | Depends on |
|---|---|---|---|---|---|---|
| OBS-001 | Structured logging & tracing (Serilog + OpenTelemetry) | Backend | S | P0 | ⬜ | FND-001 |
| OBS-002 | Production metrics, dashboards & frontend error tracking | DevOps | M | P1 | ⬜ | OBS-001, FND-008 |
| OBS-003 | Alerting & on-call runbooks | DevOps | S | P2 | ⬜ | OBS-002 |

#### OBS-001 — Structured logging & tracing (Serilog + OpenTelemetry)

Serilog structured logs and OpenTelemetry traces/metrics exported via OTLP (Aspire Dashboard locally). Verify coverage of HTTP, EF Core, Redis, SignalR and background workers.

Acceptance criteria:
- [ ] Every request has a trace id propagated to logs
- [ ] EF Core, HttpClient and Redis spans visible in Aspire Dashboard
- [ ] No PII or secrets in logs (email masked, tokens never logged)

#### OBS-002 — Production metrics, dashboards & frontend error tracking

Ship OTel data to a production backend (Grafana/Prometheus/Tempo/Loki or a SaaS); dashboards for API latency, ingestion lag and SignalR connections; Sentry (or equivalent) in the frontend.

Acceptance criteria:
- [ ] Dashboards for RED metrics per endpoint
- [ ] Ingestion lag and provider error rate visible
- [ ] Frontend JS errors captured with release tags

#### OBS-003 — Alerting & on-call runbooks

Alert rules (SLO burn, ingestion stalled, DB/Redis down) routed to a channel, with runbooks in docs/runbooks.

Acceptance criteria:
- [ ] Alerts for ingestion stalled > 5 min and API error rate > 2%
- [ ] Each alert links to a runbook

### EPIC-MKT · Market Data Ingestion

Pull coin metadata and prices from external providers, store time-series in TimescaleDB and expose candles.

| ID | Feature | Area | Size | Priority | Status | Depends on |
|---|---|---|---|---|---|---|
| MKT-001 | Market data provider abstraction (CoinGecko + Simulated) | Backend | M | P0 | ✅ | FND-001 |
| MKT-002 | Coin catalog & price sync worker | Backend | M | P0 | ✅ | MKT-001 |
| MKT-003 | Price ticks hypertable & OHLCV candles endpoint | Backend | M | P0 | ✅ | MKT-002 |
| MKT-004 | Historical backfill | Backend | M | P1 | ⬜ | MKT-003 |
| MKT-005 | Single-instance ingestion (distributed lock / leader election) | Backend | S | P0 | ⬜ | MKT-002 |
| MKT-006 | Retention policies & continuous aggregates | Backend | S | P1 | ⬜ | MKT-003 |
| MKT-007 | Multi-source price aggregation & outlier filtering | Backend | L | P2 | ⬜ | MKT-001 |

#### MKT-001 — Market data provider abstraction (CoinGecko + Simulated) ✅

`IMarketDataProvider` with a CoinGecko implementation and an offline Simulated random-walk provider, switchable via `MarketData:Provider`.

Acceptance criteria:
- [x] Provider selected by configuration
- [x] Simulated provider works fully offline and seeds history
- [x] HTTP resilience (retry/timeout) on CoinGecko client

#### MKT-002 — Coin catalog & price sync worker ✅

Background worker periodically upserts the top-N coins (rank, supply, market cap, volume) and appends price ticks.

Acceptance criteria:
- [x] Top N coins synced every `SyncIntervalSeconds`
- [x] Coins are upserted idempotently by external id
- [x] Failures are logged and do not crash the host

#### MKT-003 — Price ticks hypertable & OHLCV candles endpoint ✅

TimescaleDB hypertable `market.price_ticks`; `GET /api/market/coins/{slug}/candles?interval=` aggregates with `time_bucket`.

Acceptance criteria:
- [x] Supports 5m, 15m, 1h, 4h, 1d intervals
- [x] Returns candles ordered by time with unix-second timestamps
- [x] Query uses the hypertable index (no seq scan on large ranges)

#### MKT-004 — Historical backfill

Backfill price history for newly tracked coins from the provider (respecting rate limits) so charts are useful immediately.

Acceptance criteria:
- [ ] New coins get at least 30 days of hourly history
- [ ] Backfill is resumable and rate-limit aware
- [ ] Backfill does not block live sync

#### MKT-005 — Single-instance ingestion (distributed lock / leader election)

When the API runs with multiple replicas, only one instance runs ingestion, using a Redis lock with lease renewal.

Acceptance criteria:
- [ ] Two API instances never ingest concurrently
- [ ] Lock fails over within one sync interval if the leader dies

#### MKT-006 — Retention policies & continuous aggregates

Timescale continuous aggregates for 1h/1d candles, compression and retention for raw ticks.

Acceptance criteria:
- [ ] Raw ticks compressed after 7 days and dropped after N days (configurable)
- [ ] 1h/1d candles served from continuous aggregates
- [ ] Candle endpoint latency p95 < 100 ms for 1 year of 1d candles

#### MKT-007 — Multi-source price aggregation & outlier filtering

Combine several sources (e.g. Binance WebSocket + CoinGecko) into a volume-weighted reference price with outlier rejection and source health.

Acceptance criteria:
- [ ] At least two sources supported concurrently
- [ ] Outliers beyond a configurable deviation are ignored
- [ ] Source failure degrades gracefully to the remaining sources

### EPIC-LST · Listings & Discovery

The public market overview: browse, sort, search and discover coins.

| ID | Feature | Area | Size | Priority | Status | Depends on |
|---|---|---|---|---|---|---|
| LST-001 | Coin list API & market table (sort, search, paging) | Full-stack | M | P0 | ✅ | MKT-002 |
| LST-002 | Global market stats | Full-stack | S | P0 | ✅ | MKT-002 |
| LST-003 | Top gainers, losers & trending | Full-stack | S | P1 | ⬜ | LST-001 |
| LST-004 | Categories & tags | Full-stack | M | P1 | ⬜ | MKT-002 |
| LST-005 | Global search (omnibox) | Frontend | S | P1 | ⬜ | LST-001 |
| LST-006 | 7-day sparklines in market table | Full-stack | S | P2 | ⬜ | MKT-003 |
| LST-007 | Fiat display currency (USD / VND / EUR) & converter | Full-stack | M | P1 | ⬜ | LST-001 |
| LST-008 | SEO for public pages | Frontend | M | P2 | ⬜ | LST-001 |

#### LST-001 — Coin list API & market table (sort, search, paging) ✅

`GET /api/market/coins` with sort/search/paging cached via HybridCache, rendered as the home market table.

Acceptance criteria:
- [x] Sort by rank, price, 24h change, market cap, volume
- [x] Search by name or symbol
- [x] Server-side paging with total count

#### LST-002 — Global market stats ✅

`GET /api/market/global` (total market cap, 24h volume, BTC dominance, active coins) shown in the header bar.

Acceptance criteria:
- [x] Stats refresh after every sync
- [x] Displayed on every page header

#### LST-003 — Top gainers, losers & trending

Highlight cards on the home page for top gainers/losers (24h) and trending coins (most viewed/searched).

Acceptance criteria:
- [ ] Gainers/losers filtered by minimum volume to avoid illiquid noise
- [ ] Trending based on page views over last 24h
- [ ] Cached and refreshed each sync

#### LST-004 — Categories & tags

Coin categories (Layer 1, DeFi, Stablecoins, Meme, AI…) with category pages and filters; enrich metadata (description, links) from provider.

Acceptance criteria:
- [ ] Categories synced from provider and editable by admin later
- [ ] Market table filterable by category
- [ ] Category page shows aggregate market cap and 24h change

#### LST-005 — Global search (omnibox)

Keyboard-first search (Ctrl/Cmd+K) across coins and categories with instant results.

Acceptance criteria:
- [ ] Opens with Ctrl/Cmd+K
- [ ] Results within 200 ms using a debounced API query
- [ ] Recent searches remembered locally

#### LST-006 — 7-day sparklines in market table

Tiny 7d price sparkline per row, served in a compact form from candle data.

Acceptance criteria:
- [ ] Sparkline data included or batch-fetched without N+1 calls
- [ ] Renders without layout shift

#### LST-007 — Fiat display currency (USD / VND / EUR) & converter

Sync FX rates and let users pick the display currency; add a crypto↔fiat converter widget on coin pages.

Acceptance criteria:
- [ ] FX rates refreshed at least hourly
- [ ] Currency choice persisted (local for guests, profile for users)
- [ ] All prices, market caps and charts respect the selected currency

#### LST-008 — SEO for public pages

Meta tags/Open Graph per coin, sitemap.xml, and pre-rendering or SSR strategy for coin pages.

Acceptance criteria:
- [ ] Each coin page has unique title/description/OG image
- [ ] sitemap.xml lists all coin pages
- [ ] Lighthouse SEO score ≥ 90

### EPIC-DTL · Coin Detail & Charts

Rich coin pages with stats and interactive charts.

| ID | Feature | Area | Size | Priority | Status | Depends on |
|---|---|---|---|---|---|---|
| DTL-001 | Coin detail API & page | Full-stack | M | P0 | ✅ | MKT-002 |
| DTL-002 | Interactive price chart (lightweight-charts) | Frontend | M | P0 | ✅ | MKT-003, DTL-001 |
| DTL-003 | Chart enhancements (volume, line/candle toggle, range presets) | Frontend | S | P1 | ⬜ | DTL-002 |
| DTL-004 | Live price on detail page | Frontend | XS | P1 | ⬜ | RT-001, DTL-001 |

#### DTL-001 — Coin detail API & page ✅

`GET /api/market/coins/{slug}` and a detail page with price, 24h range, supply, market cap, ATH.

Acceptance criteria:
- [x] 404 for unknown slug
- [x] Page shows key stats and last updated time

#### DTL-002 — Interactive price chart (lightweight-charts) ✅

Candlestick chart on the coin page with interval switcher, backed by the candles endpoint.

Acceptance criteria:
- [x] Interval switcher (5m–1d)
- [x] Chart resizes responsively and supports dark mode

#### DTL-003 — Chart enhancements (volume, line/candle toggle, range presets)

Volume histogram, line/candle toggle, 24h/7d/30d/1y/all presets, crosshair tooltip.

Acceptance criteria:
- [ ] Volume pane rendered below price
- [ ] Range presets map to suitable intervals
- [ ] Crosshair shows OHLCV values

#### DTL-004 — Live price on detail page

Detail page price and last candle update live from SignalR ticks.

Acceptance criteria:
- [ ] Price flashes green/red on change
- [ ] Last candle updates without refetch

### EPIC-RT · Real-time Updates

Push price updates to browsers over SignalR, scaled out with Redis.

| ID | Feature | Area | Size | Priority | Status | Depends on |
|---|---|---|---|---|---|---|
| RT-001 | SignalR market hub with ticker broadcast | Full-stack | M | P0 | ✅ | MKT-002 |
| RT-002 | Per-coin subscription groups | Backend | S | P2 | ⬜ | RT-001 |
| RT-003 | Connection status & stale-data indicator | Frontend | XS | P1 | ⬜ | RT-001 |

#### RT-001 — SignalR market hub with ticker broadcast ✅

`/hubs/market` broadcasts `TickerUpdated` after each sync; market table updates live.

Acceptance criteria:
- [x] Clients receive ticker batches after each sync
- [x] Redis backplane configured for multiple instances
- [x] Frontend reconnects automatically

#### RT-002 — Per-coin subscription groups

Clients subscribe to specific coins/pages so payloads shrink as coverage grows.

Acceptance criteria:
- [ ] Subscribe/unsubscribe hub methods
- [ ] Broadcast only to interested groups
- [ ] Payload size reduced for detail pages

#### RT-003 — Connection status & stale-data indicator

Visible live/reconnecting/offline indicator; mark data stale if no update within 2× sync interval.

Acceptance criteria:
- [ ] Indicator in header reflects hub state
- [ ] Stale badge appears when updates stop

### EPIC-WCH · Watchlist

Personal lists of coins to follow.

| ID | Feature | Area | Size | Priority | Status | Depends on |
|---|---|---|---|---|---|---|
| WCH-001 | Watchlist API & page | Full-stack | S | P0 | ✅ | ACC-001, LST-001 |
| WCH-002 | Guest watchlist merged on login | Frontend | S | P2 | ⬜ | WCH-001 |
| WCH-003 | Multiple named watchlists | Full-stack | S | P3 | ⬜ | WCH-001 |

#### WCH-001 — Watchlist API & page ✅

Authenticated `GET/PUT/DELETE /api/market/watchlist` and a watchlist page with star toggle in the market table.

Acceptance criteria:
- [x] Only the owner can read/modify their watchlist
- [x] Star toggle updates optimistically

#### WCH-002 — Guest watchlist merged on login

Guests can star coins (stored locally); stars are merged into the account on login/registration.

Acceptance criteria:
- [ ] Guest stars persisted in localStorage
- [ ] Merged without duplicates after login

#### WCH-003 — Multiple named watchlists

Users can create, rename, reorder and delete several watchlists.

Acceptance criteria:
- [ ] Up to N lists per user
- [ ] Drag-and-drop ordering

### EPIC-ACC · Basic Accounts

Minimum account features needed for MVP personalization.

| ID | Feature | Area | Size | Priority | Status | Depends on |
|---|---|---|---|---|---|---|
| ACC-001 | Register & login with JWT | Full-stack | M | P0 | ✅ | FND-001 |
| ACC-002 | Refresh token rotation, logout & current user | Full-stack | M | P0 | ✅ | ACC-001 |
| ACC-003 | Email delivery & verification | Full-stack | M | P0 | ⬜ | ACC-001 |
| ACC-004 | Password reset | Full-stack | S | P0 | ⬜ | ACC-003 |
| ACC-005 | Auth brute-force protection | Backend | S | P0 | ⬜ | ACC-001 |
| ACC-006 | Profile & preferences | Full-stack | S | P1 | ⬜ | ACC-002 |
| ACC-007 | Social login (Google) | Full-stack | S | P3 | ⬜ | ACC-002 |

#### ACC-001 — Register & login with JWT ✅

ASP.NET Core Identity users, `POST /api/auth/register` and `/login` issuing 15-minute JWT access tokens.

Acceptance criteria:
- [x] Passwords hashed by Identity, policy enforced
- [x] Login returns access token + user profile
- [x] Frontend login/register pages

#### ACC-002 — Refresh token rotation, logout & current user ✅

Rotating refresh token in an httpOnly cookie, `/refresh`, `/logout`, `/me`; reuse detection revokes the token family.

Acceptance criteria:
- [x] Refresh token stored hashed server-side
- [x] Reused refresh token revokes the whole family
- [x] Frontend silently refreshes on 401

#### ACC-003 — Email delivery & verification

Email abstraction (Mailpit locally, provider in prod) and email verification flow with signed, expiring tokens.

Acceptance criteria:
- [ ] Verification email sent on registration
- [ ] Unverified users are flagged and limited
- [ ] Local dev uses Mailpit container

#### ACC-004 — Password reset

Forgot/reset password flow that does not leak whether an email exists and revokes sessions after reset.

Acceptance criteria:
- [ ] Same response for existing and unknown emails
- [ ] Reset token single-use and expires in ≤ 30 min
- [ ] All refresh tokens revoked after reset

#### ACC-005 — Auth brute-force protection

Rate limiting on auth endpoints, Identity lockout, and generic error messages.

Acceptance criteria:
- [ ] Per-IP and per-account rate limits on login/register/reset
- [ ] Account lockout after N failed attempts
- [ ] Lockout events logged for audit

#### ACC-006 — Profile & preferences

Profile page for display name, preferred currency, theme and timezone.

Acceptance criteria:
- [ ] Preferences persisted server-side
- [ ] Applied on login across devices

#### ACC-007 — Social login (Google)

OAuth sign-in with Google linked to Identity accounts.

Acceptance criteria:
- [ ] Existing email accounts can link Google
- [ ] New users can register via Google

---

## P2 — Accounts Security & KYC

**Goal:** Exchange-grade account security, identity verification and the admin/audit foundation required before handling funds.

### EPIC-SEC · Account Security

Protect user accounts with strong authentication and visibility.

| ID | Feature | Area | Size | Priority | Status | Depends on |
|---|---|---|---|---|---|---|
| SEC-001 | Two-factor authentication (TOTP) + recovery codes | Full-stack | M | P0 | ⬜ | ACC-002 |
| SEC-002 | Sessions & device management | Full-stack | M | P0 | ⬜ | ACC-002 |
| SEC-003 | Login history & new-device alerts | Full-stack | S | P1 | ⬜ | SEC-002, NTF-001 |
| SEC-004 | Anti-phishing code | Full-stack | XS | P1 | ⬜ | NTF-001 |
| SEC-005 | API keys with HMAC signing, scopes & IP whitelist | Full-stack | L | P1 | ⬜ | SEC-001 |
| SEC-006 | Breached-password check & password policy | Backend | XS | P2 | ⬜ | ACC-001 |
| SEC-007 | Passkeys (WebAuthn) | Full-stack | M | P3 | ⬜ | SEC-001 |

#### SEC-001 — Two-factor authentication (TOTP) + recovery codes

Authenticator-app 2FA using Identity token providers, with one-time recovery codes.

Acceptance criteria:
- [ ] Enable/disable 2FA requires password + current code
- [ ] Login requires second step when enabled
- [ ] 10 single-use recovery codes generated and stored hashed

#### SEC-002 — Sessions & device management

List active sessions (device, IP, location, last seen) and revoke one or all.

Acceptance criteria:
- [ ] User sees all active refresh-token sessions
- [ ] Revoking a session invalidates it immediately
- [ ] "Log out everywhere" action

#### SEC-003 — Login history & new-device alerts

Record login attempts and email the user on login from a new device or location.

Acceptance criteria:
- [ ] Last 90 days of login history visible
- [ ] Email sent on new device login with "this wasn't me" link

#### SEC-004 — Anti-phishing code

User-defined code included in every email from CoinBucket.

Acceptance criteria:
- [ ] Code configurable in security settings
- [ ] All transactional emails include it

#### SEC-005 — API keys with HMAC signing, scopes & IP whitelist

Users create API keys (read / trade / withdraw scopes) authenticated by HMAC-SHA256 request signatures with timestamp + recvWindow.

Acceptance criteria:
- [ ] Secret shown once and stored encrypted
- [ ] Requests verified by HMAC signature and timestamp window
- [ ] Optional IP whitelist; withdraw scope requires whitelist

#### SEC-006 — Breached-password check & password policy

Reject passwords found in HIBP (k-anonymity range API) and enforce a modern policy.

Acceptance criteria:
- [ ] k-anonymity API used, full hash never sent
- [ ] Clear UX message on rejection

#### SEC-007 — Passkeys (WebAuthn)

Passwordless login and phishing-resistant second factor via passkeys.

Acceptance criteria:
- [ ] Register/remove passkeys
- [ ] Passkey accepted as second factor

### EPIC-KYC · KYC & Limits

Identity verification tiers through a provider, and limits enforced per tier.

| ID | Feature | Area | Size | Priority | Status | Depends on |
|---|---|---|---|---|---|---|
| KYC-001 | KYC module & tier model | Backend | M | P0 | ⬜ | ACC-002 |
| KYC-002 | KYC provider integration (Sumsub or Onfido) | Full-stack | L | P0 | ⬜ | KYC-001 |
| KYC-003 | Limits per tier | Backend | M | P0 | ⬜ | KYC-001 |
| KYC-004 | Admin KYC review queue | Full-stack | M | P1 | ⬜ | KYC-002, ADM-001 |
| KYC-005 | Re-verification & document expiry | Backend | S | P2 | ⬜ | KYC-002 |

#### KYC-001 — KYC module & tier model

New `Kyc` module with tiers (0: email, 1: identity, 2: address/proof of funds) and status lifecycle.

Acceptance criteria:
- [ ] Tier and status exposed via Contracts for other modules
- [ ] Status transitions are audited

#### KYC-002 — KYC provider integration (Sumsub or Onfido)

Embed provider SDK in the frontend, receive verification results via signed webhooks.

Acceptance criteria:
- [ ] Webhook signatures verified; idempotent processing
- [ ] No raw documents stored on our side
- [ ] User sees verification status and next steps

#### KYC-003 — Limits per tier

Configurable daily/monthly limits for trading, deposits and withdrawals per tier, checked by other modules through Contracts.

Acceptance criteria:
- [ ] Limits configurable without deploy
- [ ] Exceeding a limit returns a clear error code

#### KYC-004 — Admin KYC review queue

Manual review queue for provider "review needed" outcomes, with decision and notes.

Acceptance criteria:
- [ ] Reviewers can approve/reject with reason
- [ ] Every decision written to the audit log

#### KYC-005 — Re-verification & document expiry

Periodic re-KYC and handling of expired documents.

Acceptance criteria:
- [ ] Users notified before expiry
- [ ] Tier downgraded automatically when expired

### EPIC-AUD · Audit & Data Protection

Tamper-evident audit trail and data protection obligations.

| ID | Feature | Area | Size | Priority | Status | Depends on |
|---|---|---|---|---|---|---|
| AUD-001 | Append-only audit log | Backend | M | P0 | ⬜ | FND-001 |
| AUD-002 | Admin audit viewer | Frontend | S | P1 | ⬜ | AUD-001, ADM-001 |
| AUD-003 | GDPR / PDPD data export & deletion | Full-stack | M | P2 | ⬜ | AUD-001 |

#### AUD-001 — Append-only audit log

Shared audit log (who, what, when, from where, before/after) for security-relevant and financial actions, hash-chained for tamper evidence.

Acceptance criteria:
- [ ] Writes are append-only at DB permission level
- [ ] Entries hash-chained and verifiable
- [ ] Searchable by user, action and time

#### AUD-002 — Admin audit viewer

Admin UI to search and export audit entries.

Acceptance criteria:
- [ ] Filter by actor, subject, action, date
- [ ] CSV export restricted to compliance role

#### AUD-003 — GDPR / PDPD data export & deletion

User data export and account closure honoring legal retention requirements (Vietnam PDPD, GDPR).

Acceptance criteria:
- [ ] Export delivered as downloadable archive
- [ ] Deletion pseudonymizes data that must be retained

### EPIC-NTF · Notifications

Transactional email and in-app notifications.

| ID | Feature | Area | Size | Priority | Status | Depends on |
|---|---|---|---|---|---|---|
| NTF-001 | Notifications module & email templates | Backend | M | P0 | ⬜ | ACC-003 |
| NTF-002 | In-app notification center | Full-stack | M | P2 | ⬜ | NTF-001, RT-001 |
| NTF-003 | Notification preferences | Full-stack | S | P2 | ⬜ | NTF-001 |

#### NTF-001 — Notifications module & email templates

Module consuming integration events and sending templated, localized emails through a queue with retries.

Acceptance criteria:
- [ ] Templates versioned in repo
- [ ] Delivery retried with backoff; failures visible
- [ ] Other modules trigger emails only via integration events

#### NTF-002 — In-app notification center

Bell icon with unread count, pushed in real time via SignalR.

Acceptance criteria:
- [ ] Unread count updates live
- [ ] Mark as read / mark all read

#### NTF-003 — Notification preferences

Per-channel, per-category opt-in/out (security emails cannot be disabled).

Acceptance criteria:
- [ ] Preferences respected by sender
- [ ] Security notifications always sent

### EPIC-ADM · Admin Portal Foundation

Back-office for operations, support and compliance staff.

| ID | Feature | Area | Size | Priority | Status | Depends on |
|---|---|---|---|---|---|---|
| ADM-001 | Admin app shell & RBAC | Full-stack | L | P0 | ⬜ | SEC-001 |
| ADM-002 | User management | Full-stack | M | P1 | ⬜ | ADM-001 |

#### ADM-001 — Admin app shell & RBAC

Separate admin area/app with role-based access (support, compliance, ops, finance, super-admin); 2FA mandatory for staff.

Acceptance criteria:
- [ ] Roles and permissions defined in code and seeded
- [ ] Staff access requires 2FA and is IP-restricted
- [ ] All admin actions audited

#### ADM-002 — User management

Search users, view profile/KYC/security status, freeze/unfreeze accounts, force logout.

Acceptance criteria:
- [ ] Freeze blocks login and all financial actions
- [ ] Actions require reason and are audited

---

## P3 — Spot Exchange

**Goal:** A working spot exchange on internal (testnet-funded) balances: ledger, matching engine, trading UI and public API.

### EPIC-LED · Ledger & Balances

Double-entry ledger that is the single source of truth for every balance.

| ID | Feature | Area | Size | Priority | Status | Depends on |
|---|---|---|---|---|---|---|
| LED-001 | Double-entry ledger | Backend | L | P0 | ⬜ | AUD-001 |
| LED-002 | Balances projection (available / locked) | Backend | M | P0 | ⬜ | LED-001 |
| LED-003 | Idempotency keys infrastructure | Backend | S | P0 | ⬜ | FND-001 |
| LED-004 | Admin adjustments with dual approval | Full-stack | M | P1 | ⬜ | LED-001, ADM-001 |
| LED-005 | Ledger integrity checks | Backend | S | P1 | ⬜ | LED-002 |

#### LED-001 — Double-entry ledger

Wallet module ledger with accounts per user/asset and balanced journal entries using decimal(38,18) (see ADR-0005).

Acceptance criteria:
- [ ] Every journal entry sums to zero per asset
- [ ] Entries immutable; corrections via reversal entries
- [ ] Property-based tests for balance invariants

#### LED-002 — Balances projection (available / locked)

Fast balance reads with available/locked split, updated transactionally with ledger entries.

Acceptance criteria:
- [ ] Balance never negative (DB constraint + domain check)
- [ ] Locks/unlocks are idempotent by reference id

#### LED-003 — Idempotency keys infrastructure

`Idempotency-Key` header support for all money-moving commands, stored in Redis/Postgres with response replay.

Acceptance criteria:
- [ ] Repeated request returns the original response
- [ ] Concurrent duplicates handled safely

#### LED-004 — Admin adjustments with dual approval

Manual credits/debits require maker-checker approval by two different staff members.

Acceptance criteria:
- [ ] Creator cannot approve own adjustment
- [ ] Adjustment linked to ticket/reason and audited

#### LED-005 — Ledger integrity checks

Scheduled job verifying balances = sum of entries and alerting on drift.

Acceptance criteria:
- [ ] Runs at least hourly
- [ ] Drift raises a critical alert

### EPIC-TRD · Spot Trading Engine

Orders, matching and settlement (see ADR-0006).

| ID | Feature | Area | Size | Priority | Status | Depends on |
|---|---|---|---|---|---|---|
| TRD-001 | Trading pairs configuration | Backend | S | P0 | ⬜ | LED-001 |
| TRD-002 | Order placement API (limit / market, GTC / IOC / FOK, post-only) | Backend | L | P0 | ⬜ | TRD-001, LED-002, LED-003 |
| TRD-003 | Matching engine core | Backend | XL | P0 | ⬜ | TRD-001 |
| TRD-004 | Engine persistence: command log, snapshots, recovery | Backend | L | P0 | ⬜ | TRD-003 |
| TRD-005 | Trade settlement into ledger | Backend | M | P0 | ⬜ | TRD-003, LED-002 |
| TRD-006 | Cancel, cancel-all & order amend | Backend | S | P0 | ⬜ | TRD-002 |
| TRD-007 | Stop-limit orders | Backend | M | P1 | ⬜ | TRD-003 |
| TRD-008 | Maker/taker fee schedule & VIP tiers | Backend | M | P1 | ⬜ | TRD-005 |
| TRD-009 | Risk controls: self-trade prevention & price bands | Backend | M | P1 | ⬜ | TRD-003 |

#### TRD-001 — Trading pairs configuration

Pairs with base/quote assets, tick size, lot size, min notional, status (trading/halted).

Acceptance criteria:
- [ ] Pairs managed via admin API
- [ ] Order validation uses pair filters

#### TRD-002 — Order placement API (limit / market, GTC / IOC / FOK, post-only)

Validate, lock funds and submit orders to the engine; amounts as strings in the API.

Acceptance criteria:
- [ ] Funds locked before order reaches the engine
- [ ] Client order id supported for idempotency
- [ ] All time-in-force options behave per spec

#### TRD-003 — Matching engine core

Single-threaded, in-memory price-time-priority order book per pair, deterministic, emitting trade/order events.

Acceptance criteria:
- [ ] Deterministic: replaying the command log reproduces identical state
- [ ] ≥ 50k orders/s per pair on a dev machine (benchmark)
- [ ] Exhaustive unit and property-based tests

#### TRD-004 — Engine persistence: command log, snapshots, recovery

Durable sequenced command log plus periodic snapshots; recovery on restart without loss.

Acceptance criteria:
- [ ] Kill -9 during load recovers with no lost or duplicated fills
- [ ] Snapshot + replay restore time < 30 s

#### TRD-005 — Trade settlement into ledger

Engine fills settle atomically into the ledger (buyer/seller/fee accounts), exactly once.

Acceptance criteria:
- [ ] Each fill settled exactly once (idempotent by trade id)
- [ ] Ledger invariants hold after settlement

#### TRD-006 — Cancel, cancel-all & order amend

Cancel by id/client id, cancel all per pair, and amend quantity down.

Acceptance criteria:
- [ ] Locked funds released on cancel
- [ ] Cancel of filled order returns proper error

#### TRD-007 — Stop-limit orders

Trigger orders activated by last trade price.

Acceptance criteria:
- [ ] Triggers evaluated deterministically inside the engine
- [ ] Triggered orders visible in history with trigger time

#### TRD-008 — Maker/taker fee schedule & VIP tiers

Configurable fee rates per tier based on 30-day volume; fees booked to revenue accounts.

Acceptance criteria:
- [ ] Fee computed with correct rounding rules
- [ ] 30-day volume tier recalculated daily

#### TRD-009 — Risk controls: self-trade prevention & price bands

STP modes and rejection of orders outside a price band; per-pair circuit breaker halts.

Acceptance criteria:
- [ ] STP mode configurable per order
- [ ] Orders outside band rejected
- [ ] Automatic halt on extreme moves

### EPIC-MDX · Exchange Market Data

Market data generated by our own exchange.

| ID | Feature | Area | Size | Priority | Status | Depends on |
|---|---|---|---|---|---|---|
| MDX-001 | Order book depth stream | Full-stack | M | P0 | ⬜ | TRD-003 |
| MDX-002 | Public trades feed | Full-stack | S | P0 | ⬜ | TRD-005 |
| MDX-003 | Candles & 24h tickers from own trades | Backend | M | P1 | ⬜ | MDX-002, MKT-006 |

#### MDX-001 — Order book depth stream

Aggregated depth snapshots + incremental diffs with sequence numbers over WebSocket/SignalR.

Acceptance criteria:
- [ ] Clients can detect gaps via sequence ids and resync
- [ ] Depth levels 5/20/100

#### MDX-002 — Public trades feed

Real-time recent trades per pair and REST history.

Acceptance criteria:
- [ ] Trades pushed within 100 ms of match

#### MDX-003 — Candles & 24h tickers from own trades

Build OHLCV candles and 24h ticker stats for exchange pairs in TimescaleDB.

Acceptance criteria:
- [ ] Candles consistent with trade history
- [ ] Ticker stats updated in real time

### EPIC-TUI · Trading UI

The Binance-style trading screen.

| ID | Feature | Area | Size | Priority | Status | Depends on |
|---|---|---|---|---|---|---|
| TUI-001 | Trade page layout | Frontend | L | P0 | ⬜ | MDX-001, MDX-002 |
| TUI-002 | Order form (limit / market / stop-limit) | Frontend | M | P0 | ⬜ | TUI-001, TRD-002 |
| TUI-003 | Open orders, order history & trade history | Frontend | M | P0 | ⬜ | TRD-006 |
| TUI-004 | Assets / balances page | Frontend | S | P0 | ⬜ | LED-002 |

#### TUI-001 — Trade page layout

Responsive layout with chart, order book, recent trades, pair selector and order form.

Acceptance criteria:
- [ ] Works on desktop and mobile breakpoints
- [ ] Order book renders at 10+ updates/s without jank

#### TUI-002 — Order form (limit / market / stop-limit)

Order entry with balance display, percentage sliders, validation against pair filters.

Acceptance criteria:
- [ ] Client-side validation mirrors server filters
- [ ] Clear error messages from API codes

#### TUI-003 — Open orders, order history & trade history

Tabs under the chart with live updates and cancel actions.

Acceptance criteria:
- [ ] Open orders update live via user stream
- [ ] History paginated and filterable

#### TUI-004 — Assets / balances page

Balances per asset with available/locked and estimated value.

Acceptance criteria:
- [ ] Total estimated value in selected fiat
- [ ] Hide small balances option

### EPIC-API · Public Trading API

Programmatic access for algo traders and market makers.

| ID | Feature | Area | Size | Priority | Status | Depends on |
|---|---|---|---|---|---|---|
| API-001 | Public REST API v1 (market + trading) | Backend | L | P1 | ⬜ | SEC-005, TRD-002 |
| API-002 | Public WebSocket streams | Backend | M | P1 | ⬜ | MDX-001 |
| API-003 | Rate limits & request weights | Backend | M | P1 | ⬜ | API-001 |

#### API-001 — Public REST API v1 (market + trading)

Versioned REST API authenticated by API keys (HMAC), mirroring common exchange conventions.

Acceptance criteria:
- [ ] Separate versioned route group /api/v1/public
- [ ] Documented error codes
- [ ] Published API docs (Scalar)

#### API-002 — Public WebSocket streams

Market streams (depth, trades, ticker, candles) and authenticated user data stream (orders, balances).

Acceptance criteria:
- [ ] User stream authenticated with listen key or signed request
- [ ] Heartbeats and reconnection guidance documented

#### API-003 — Rate limits & request weights

Redis-backed weighted rate limiting per IP / per key with headers exposing usage.

Acceptance criteria:
- [ ] 429 with Retry-After when exceeded
- [ ] Usage headers on every response

### EPIC-ADX · Exchange Operations

Admin tooling to run the exchange.

| ID | Feature | Area | Size | Priority | Status | Depends on |
|---|---|---|---|---|---|---|
| ADX-001 | Pair & fee management UI | Full-stack | M | P1 | ✅ | TRD-001, TRD-008, ADM-001 |
| ADX-002 | Exchange ops dashboard | Full-stack | M | P2 | ✅ | TRD-004, OBS-002 |

#### ADX-001 — Pair & fee management UI ✅

List/halt/resume pairs and edit fee tiers with approval and audit.

Acceptance criteria:
- [x] Halting a pair cancels or freezes orders per policy
- [x] Changes audited

#### ADX-002 — Exchange ops dashboard ✅

Engine health, queue lag, volume, open interest and settlement status in one view.

Acceptance criteria:
- [x] Engine lag and last sequence visible
- [x] Settlement backlog alerts

---

## P4 — Wallets, Real Money & Compliance

**Goal:** Real deposits and withdrawals with secure custody, reconciliation and AML compliance — production launch readiness.

### EPIC-CUS · Custody & On-chain Wallets

Deposit and withdraw crypto securely (see ADR-0007). Testnet first.

| ID | Feature | Area | Size | Priority | Status | Depends on |
|---|---|---|---|---|---|---|
| CUS-001 | Custody provider evaluation spike | Docs | M | P0 | ⬜ | — |
| CUS-002 | Wallet module: chain & asset registry | Backend | M | P0 | ⬜ | LED-001, CUS-001 |
| CUS-003 | Deposit address generation | Backend | M | P0 | ⬜ | CUS-002 |
| CUS-004 | Deposit detection & confirmations | Backend | L | P0 | ⬜ | CUS-003 |
| CUS-005 | Withdrawal request flow | Full-stack | L | P0 | ⬜ | CUS-002, SEC-001, KYC-003 |
| CUS-006 | Withdrawal risk review & multi-approval | Full-stack | M | P0 | ⬜ | CUS-005, AML-001 |
| CUS-007 | Withdrawal broadcast & tracking | Backend | M | P0 | ⬜ | CUS-006 |
| CUS-008 | Hot/cold wallet rebalancing | DevOps | M | P1 | ⬜ | CUS-007 |

#### CUS-001 — Custody provider evaluation spike

Compare MPC custody providers (Fireblocks, BitGo, Cobo…) vs self-hosted HD wallets on security, cost, chains, licensing; update ADR-0007.

Acceptance criteria:
- [ ] Decision matrix and recommendation documented
- [ ] Proof of concept on testnet with chosen option

#### CUS-002 — Wallet module: chain & asset registry

Assets, networks (BTC, ETH/ERC-20, TRON/TRC-20, BSC/BEP-20), confirmations, fees, min amounts, deposit/withdraw toggles.

Acceptance criteria:
- [ ] Asset-network matrix configurable
- [ ] Deposit/withdraw can be suspended per network

#### CUS-003 — Deposit address generation

Per-user deposit addresses (and memo/tag where needed) per network via custody provider or HD derivation.

Acceptance criteria:
- [ ] Addresses unique per user/network
- [ ] Memo-based networks handled
- [ ] No private keys in the application database

#### CUS-004 — Deposit detection & confirmations

Detect incoming transfers (provider webhooks or indexer), track confirmations, credit ledger exactly once, handle reorgs.

Acceptance criteria:
- [ ] Credit only after required confirmations
- [ ] Reorg handling reverses unconfirmed credits
- [ ] Idempotent by tx hash + output index

#### CUS-005 — Withdrawal request flow

Withdrawals with address book/whitelist, 2FA + email confirmation, limits and new-address cool-down.

Acceptance criteria:
- [ ] 2FA and email confirmation required
- [ ] 24h cool-down for new whitelist addresses
- [ ] Funds locked at request time

#### CUS-006 — Withdrawal risk review & multi-approval

Risk scoring, auto-approve thresholds, manual review queue with multi-approval for large amounts.

Acceptance criteria:
- [ ] Amounts above threshold require two approvers
- [ ] Risk rules configurable

#### CUS-007 — Withdrawal broadcast & tracking

Sign and broadcast via custody, track status, handle failures/refunds.

Acceptance criteria:
- [ ] Status visible to user with tx hash
- [ ] Failed withdrawals refunded via ledger reversal

#### CUS-008 — Hot/cold wallet rebalancing

Policies keeping hot wallet within thresholds; cold storage movements with manual multi-party approval.

Acceptance criteria:
- [ ] Hot wallet balance alerts at min/max thresholds
- [ ] Cold movements require quorum approval

### EPIC-RCN · Reconciliation & Reserves

Prove that customer funds are fully backed.

| ID | Feature | Area | Size | Priority | Status | Depends on |
|---|---|---|---|---|---|---|
| RCN-001 | On-chain vs ledger reconciliation | Backend | M | P0 | ⬜ | CUS-004, LED-005 |
| RCN-002 | Proof of reserves | Full-stack | L | P2 | ⬜ | RCN-001 |
| RCN-003 | Financial reporting exports | Backend | S | P1 | ⬜ | LED-001 |

#### RCN-001 — On-chain vs ledger reconciliation

Daily reconciliation of custody balances against ledger liabilities per asset.

Acceptance criteria:
- [ ] Discrepancies raise critical alerts
- [ ] Reports archived for audit

#### RCN-002 — Proof of reserves

Merkle-tree liabilities proof users can verify, plus published reserve addresses.

Acceptance criteria:
- [ ] User can verify inclusion of their balance
- [ ] Published periodically

#### RCN-003 — Financial reporting exports

Exports for accounting: revenue (fees), liabilities, deposits/withdrawals.

Acceptance criteria:
- [ ] Monthly reports generated automatically
- [ ] Exports reproducible from ledger

### EPIC-AML · AML & Regulatory Compliance

Meet AML/CFT obligations for a licensed virtual asset service provider.

| ID | Feature | Area | Size | Priority | Status | Depends on |
|---|---|---|---|---|---|---|
| AML-001 | Blockchain transaction monitoring & case management | Full-stack | L | P0 | ⬜ | CUS-004 |
| AML-002 | Sanctions & PEP screening | Backend | M | P0 | ⬜ | KYC-002 |
| AML-003 | Travel rule compliance | Backend | L | P1 | ⬜ | CUS-005 |
| AML-004 | Geo-blocking & jurisdiction rules | Full-stack | S | P0 | ⬜ | KYC-001 |
| AML-005 | Regulatory reporting (STR/SAR) | Backend | M | P1 | ⬜ | AML-001 |

#### AML-001 — Blockchain transaction monitoring & case management

Screen deposits/withdrawals with Chainalysis/Elliptic/TRM; alerts become cases for compliance review.

Acceptance criteria:
- [ ] Every deposit and withdrawal address screened
- [ ] High-risk results block and open a case
- [ ] Case decisions audited

#### AML-002 — Sanctions & PEP screening

Screen users at onboarding and continuously against sanctions/PEP lists.

Acceptance criteria:
- [ ] Matches freeze account pending review
- [ ] Ongoing re-screening scheduled

#### AML-003 — Travel rule compliance

Exchange originator/beneficiary info with other VASPs for qualifying transfers (e.g. via TRP/Notabene).

Acceptance criteria:
- [ ] Threshold-based travel rule data collection
- [ ] Counterparty VASP data exchange integrated

#### AML-004 — Geo-blocking & jurisdiction rules

Block restricted jurisdictions by KYC country and IP; configurable rule set.

Acceptance criteria:
- [ ] Restricted countries cannot onboard
- [ ] Rule changes audited

#### AML-005 — Regulatory reporting (STR/SAR)

Generate suspicious transaction reports and regulator exports per jurisdiction.

Acceptance criteria:
- [ ] Report generated from a case
- [ ] Submission tracked

### EPIC-FIA · Fiat Rails

Buy and sell crypto with fiat.

| ID | Feature | Area | Size | Priority | Status | Depends on |
|---|---|---|---|---|---|---|
| FIA-001 | Fiat on-ramp (card / bank) via provider | Full-stack | L | P2 | ⬜ | KYC-002, LED-001 |
| FIA-002 | Fiat withdrawal to bank | Full-stack | L | P3 | ⬜ | FIA-001 |

#### FIA-001 — Fiat on-ramp (card / bank) via provider

Integrate a regulated on-ramp provider for buying crypto with card/bank transfer.

Acceptance criteria:
- [ ] Provider webhooks credit ledger idempotently
- [ ] Fees and quotes shown before purchase

#### FIA-002 — Fiat withdrawal to bank

Off-ramp to bank accounts with name matching and limits.

Acceptance criteria:
- [ ] Bank account ownership verified
- [ ] Limits per KYC tier enforced

### EPIC-OPS · Production Readiness

Security, resilience and performance gates before going live with real money.

| ID | Feature | Area | Size | Priority | Status | Depends on |
|---|---|---|---|---|---|---|
| OPS-001 | Infrastructure security hardening | DevOps | L | P0 | ⬜ | FND-008 |
| OPS-002 | Backups, disaster recovery & BCP | DevOps | M | P0 | ⬜ | FND-008 |
| OPS-003 | Load & chaos testing | DevOps | M | P1 | ⬜ | TRD-004 |
| OPS-004 | Penetration test & bug bounty | Security | M | P0 | ⬜ | OPS-001 |

#### OPS-001 — Infrastructure security hardening

WAF/DDoS protection, KMS/HSM for secrets and signing keys, network segmentation, least-privilege IAM.

Acceptance criteria:
- [ ] Secrets/keys in KMS/HSM only
- [ ] Private network for DB/Redis/engine
- [ ] CIS benchmark checks pass

#### OPS-002 — Backups, disaster recovery & BCP

PITR backups, tested restore drills, documented RPO/RTO and failover runbooks.

Acceptance criteria:
- [ ] Restore drill performed and documented
- [ ] RPO ≤ 5 min, RTO ≤ 1 h verified

#### OPS-003 — Load & chaos testing

Load tests (k6/NBomber) on API, engine and WebSockets; failure injection on DB/Redis/engine.

Acceptance criteria:
- [ ] Target throughput documented and met
- [ ] Graceful degradation verified

#### OPS-004 — Penetration test & bug bounty

External pentest before launch and a bug bounty program afterwards.

Acceptance criteria:
- [ ] All critical/high findings fixed before launch
- [ ] Bug bounty scope published

---

## P5 — Growth & New Products

**Goal:** Engagement features and additional financial products once the core exchange is stable.

### EPIC-GRW · Engagement

Features that bring users back.

| ID | Feature | Area | Size | Priority | Status | Depends on |
|---|---|---|---|---|---|---|
| GRW-001 | Price alerts | Full-stack | M | P1 | ⬜ | NTF-001, MKT-002 |
| GRW-002 | News & announcements feed | Full-stack | M | P2 | ⬜ | LST-004 |
| GRW-003 | Portfolio tracker | Full-stack | M | P2 | ⬜ | LED-002 |
| GRW-004 | Internationalization (English / Vietnamese) | Frontend | M | P1 | ⬜ | FND-001 |
| GRW-005 | PWA & mobile app | Frontend | XL | P2 | ⬜ | TUI-001 |
| GRW-006 | Referral program | Full-stack | M | P2 | ⬜ | TRD-008 |

#### GRW-001 — Price alerts

Alerts on price thresholds and % moves delivered via email/push/in-app.

Acceptance criteria:
- [ ] Alert evaluated on each tick batch
- [ ] Delivered within 1 minute of trigger
- [ ] Alert limits per user

#### GRW-002 — News & announcements feed

Aggregated crypto news per coin plus CoinBucket announcements.

Acceptance criteria:
- [ ] News tagged to coins
- [ ] Announcements managed by admin

#### GRW-003 — Portfolio tracker

Portfolio value and P&L over time for exchange balances and manually added holdings.

Acceptance criteria:
- [ ] Historical portfolio chart
- [ ] Cost basis & unrealized P&L

#### GRW-004 — Internationalization (English / Vietnamese)

i18n framework, translated UI and localized number/date formatting.

Acceptance criteria:
- [ ] Language switcher persisted
- [ ] All user-facing strings externalized

#### GRW-005 — PWA & mobile app

Installable PWA first, then native app (React Native) sharing API client.

Acceptance criteria:
- [ ] PWA installable with offline shell
- [ ] Push notifications supported

#### GRW-006 — Referral program

Referral codes with fee-share rewards paid via ledger.

Acceptance criteria:
- [ ] Rewards computed from referee fees
- [ ] Fraud checks on self-referrals

### EPIC-PRD · New Financial Products

Products that extend beyond spot trading. Each requires separate legal review.

| ID | Feature | Area | Size | Priority | Status | Depends on |
|---|---|---|---|---|---|---|
| PRD-001 | Convert (instant swap) | Full-stack | M | P1 | ⬜ | TRD-005 |
| PRD-002 | Staking / Earn | Full-stack | L | P2 | ⬜ | CUS-007 |
| PRD-003 | P2P marketplace | Full-stack | XL | P3 | ⬜ | LED-002, KYC-003 |
| PRD-004 | Margin & futures trading | Backend | XL | P3 | ⬜ | TRD-003 |

#### PRD-001 — Convert (instant swap)

Quote-and-execute conversion between assets using the order books.

Acceptance criteria:
- [ ] Quote valid for N seconds
- [ ] Slippage protection

#### PRD-002 — Staking / Earn

Flexible and locked earn products with daily reward accrual.

Acceptance criteria:
- [ ] Rewards accrued via ledger daily
- [ ] Clear risk disclosures

#### PRD-003 — P2P marketplace

Peer-to-peer fiat trading with escrow, chat and dispute resolution.

Acceptance criteria:
- [ ] Escrow via ledger locks
- [ ] Dispute workflow for support

#### PRD-004 — Margin & futures trading

Isolated/cross margin and perpetual futures with liquidation engine and insurance fund.

Acceptance criteria:
- [ ] Separate legal approval obtained
- [ ] Liquidation engine simulated under stress
