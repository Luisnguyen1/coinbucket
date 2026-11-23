# Night Orchestration — CoinBucket Full Implementation

> **STATE FILE.** The main agent (orchestrator) updates this after every wave. Sub-agents read it for
> context. If you are a future context window of the orchestrator: resume from "Current state" below,
> do not re-plan from scratch.

## Mission

Implement the full CoinBucket backlog (github.com/Luisnguyen1/coinbucket issues, 187 open issues,
phases P1–P5) on top of the existing modular monolith. Bar: Binance/CoinMarketCap production level.
Vietnamese is the primary UI language, English secondary. UI follows the impeccable skill
(Operate mode for app UI; craft-floor rules; no slop). Reuse libraries; nothing from scratch that
doesn't need it. Orchestrator spawns sub-agents in waves and integrates/commits between waves.

## Ground rules for ALL sub-agents (include in every brief)

1. Work directly in the repo at `C:\Users\Van Manh HPC-01\Desktop\coinbucket`. **Never run any git
   command** (orchestrator commits centrally). No branches, no PRs.
2. Read `AGENTS.md` first — architecture rules are enforced by tests. Read relevant repo skills:
   `.claude/skills/new-module`, `new-endpoint`, `ef-migration`, `new-frontend-feature`.
3. **Shared-file ownership:** do NOT edit `backend/CoinBucket.slnx`, `backend/Directory.Packages.props`,
   `backend/src/Api/CoinBucket.Api/Program.cs`, `frontend/package.json`, or root `docker-compose.yml`.
   If you need a new NuGet package → check `backend/Directory.Packages.props` (orchestrator pre-added
   a set); if missing, note it in your final report instead of editing. If you create a new module,
   leave slnx/Program.cs wiring to the orchestrator (list exactly what to add in your report).
   Exception: `dotnet sln add` IS allowed for brand-new module projects (run it once at the very end).
4. Verify with targeted builds: `dotnet build <specific.csproj>` or
   `dotnet test backend/tests/CoinBucket.Modules.<M>.UnitTests`. Full-solution builds and
   integration tests are run by the orchestrator at wave end. Frontend: `npm run typecheck`,
   `npm run test`, and `npx tsr generate` before typecheck if you added routes.
5. Conventions: sealed internal handlers, Result/Error pattern, FluentValidation, TimeProvider,
   Guid.CreateVersion7(), decimal(38,18) for money, snake_case DB, AsNoTracking reads,
   source-generated LoggerMessage, warnings-as-errors, CSharpier 120 cols. `dotnet csharpier format <files>`.
6. i18n: ALL user-facing frontend strings go through i18n (VI is source language, EN translation).
   Backend emails/notifications: VI + EN templates.
7. Amounts in trading/ledger APIs are JSON **strings** (ADR-0005).

## Wave plan

- **Wave 1 — P1 completion** (parallel agents):
  - A1 FE-Foundation: i18n infra (i18next, VI default + EN), design system (dark crypto theme,
    Be Vietnam Pro font, tokens in index.css, shadcn components), app shell (header/footer/lang +
    currency switchers, connection status), retrofit existing routes with i18n. Files:
    `frontend/src/{lib/i18n*,components/ui/**,components/layout/**,routes/**,features/**` (text only).
  - A2 BE-Market: MKT-004 backfill, MKT-005 leader election (Redis lock), MKT-006 retention +
    continuous aggregates, LST-003 gainers/losers/trending, LST-004 categories, LST-006 sparkline
    endpoint, LST-007 FX rates endpoint, RT-002 hub groups. Module: `backend/src/Modules/Market`.
  - A3 BE-Identity: ACC-003 email abstraction (MailKit + Mailpit dev) + verification, ACC-004
    password reset, ACC-005 lockout hardening + audit events, ACC-006 profile/preferences (incl.
    preferred currency + language persisted). Module: `backend/src/Modules/Identity`.
  - A4 BE-OBS/Infra: OBS-001 Serilog enrichment + OTel spans coverage (EF, HttpClient, Redis,
    SignalR), FND-007 CI gen:api check + regenerate types now, FND-008 Dockerfiles (API + frontend,
    multi-stage non-root) + staging deploy workflow + Mailpit in compose (compose edit: A4 owns it
    in this wave). No Program.cs edits beyond observability defaults? → NO: report needed wiring.
- **Wave 2 — P2**: B1 BE-SEC (SEC-001 TOTP, SEC-002 sessions, SEC-003 login history, SEC-004
  anti-phish, SEC-005 API keys HMAC, SEC-006 HIBP, SEC-007 passkeys), B2 BE-KYC+AUD (KYC module +
  simulated provider, limits, audit log module append-only hash-chained, GDPR export), B3 BE-NTF
  (notifications module, email templates VI/EN, in-app center + SignalR, prefs), B4 FE-P2 (security
  center, sessions, API keys page, KYC flow, notifications bell, admin shell + user mgmt + audit
  viewer; runs after B1–B3 finish).
- **Wave 3 — P3**: C1 BE-LED (double-entry ledger module, balances, idempotency infra, adjustments,
  integrity), C2 BE-TRD-core (in-memory matching engine, scaled int, price-time, GTC/IOC/FOK/
  post-only/market, STP, price bands, stop-limit, benchmarks + property tests), then C3 BE-TRD-host
  (engine host Channels, command log + snapshot recovery, order API, cancel/amend, settlement,
  fees/VIP, projections), C4 BE-MDX (/hubs/exchange depth/trades/candles/ticker), C5 FE-TUI (trading
  terminal), C6 BE-API (public /api/v1 REST+WS, HMAC, rate limits) + ADX.
- **Wave 4 — P4/P5 + polish**: D1 BE-CUS (wallet module, simulated custody provider, deposits/
  withdrawals flows + approvals), D2 BE-GRW (price alerts, portfolio, referral, convert), D3 FE-P4
  (wallet UI, alerts, portfolio, convert), D4 polish pass (impeccable audit + browser visual QA of
  all pages, landing page taste pass, SEO LST-008, i18n completeness audit).

## Current state — FINAL WAVE (post-quota-reset)

Waves 1-4 all COMMITTED (723/723 backend, FE green). Final parallel wave RUNNING (4 agents):
- **E1 FE-features** (fe4ae771): /portfolio, /convert, alerts UI (coin page + /account/alerts), header
  Portfolio/Convert nav + Cmd+K omnibox (LST-005), guest watchlist merge (WCH-002), coin-page SEO head
  via seoMeta. Owns features/growth/**, those routes, header, coins.$slug.
- **E2 Passkeys** (90025ea4): SEC-007 WebAuthn in Identity — register/verify, second-factor AND
  passwordless flows, clone detection. Owns Modules/Identity.
- **E3 Arch refactor** (a796d48b): ITradingOrdersApi/ITradingMarketDataApi facades in Trading.Contracts;
  PublicApi → Contracts-only; add PublicApi to ModuleNames; PublicApi+Trading integration green.
- **E4 SEO/landing** (ec248429): src/lib/seo.ts (seoMeta signature pinned for E1), index.html meta,
  per-route head (owns __root/login/register/watchlist/assets heads), sitemap/robots static, compact
  hero band on /, docs/seo.md. OG image: SVG + documented PNG gap.
- Local API on :5080 (simulated, demo bot) running for agents' live verification.
- After all land: integrate (schema regen, full backend+FE verify, csharpier, commit), then MAIN-AGENT
  browser visual QA pass (browser-use skill), then final report.

## Wave log

### Final wave reports

**E1 FE-features — DONE (137/137 tests, lint 0 err, typecheck+build green). /portfolio (area chart,
7/30/90d), /convert (debounced quote, 15s expiry ring, per-gesture idempotency, error map), alerts
(bell dialog on coin page + /account/alerts + nav restore), header More menu + mobile, Cmd/Ctrl+K
omnibox (cmdk, recents cb:recent-searches), guest watchlist (cb:guest-watchlist snapshots, dedupe
merge on login incl. login-2fa, keep-on-failure), coin-page SEO head. Pinned types verified vs
backend source: alerts numbers/lowercase/409 Market.AlertLimitReached; portfolio/convert strings.
Also fixed pre-existing withdraw-form lint + orders-strip TS2589 (grown i18n dictionary).
INTEGRATION: verify live login (E1 saw 500 mid-run during E2's in-flight Identity edits — E2's final
59/59 suggests transient).**

**E3 Arch refactor — still running.**

**E2 Passkeys — DONE (SEC-007 closed; 59/59 Identity integration incl. 11 new; migration
20261112164133_AddPasskeyCredentials). Endpoints /api/auth/passkeys/{register/options,register/verify,
login/options,login/verify,passwordless/options,passwordless/verify} + GET/DELETE; exact FE contract
in report above (base64url ceremony; usernameless via empty allowCredentials; opaque GUID handle).
Clone detection → revoke + audit + Security notification. amr: pwd+webauthn / webauthn. Challenges in
Redis (Lua single-use, purpose-bound, 3min). Transitive CVE: System.Formats.Cbor pinned 10.0.15 via
CentralPackageTransitivePinningEnabled in Directory.Packages.props. DEFERRED: FE wiring + 2FA-status
passkey flag. NOTE: killed stale local API exe lock (PID 32396) at integration time.**

**E1 FE-features / E3 Arch refactor — still running.**

**E4 SEO/landing — DONE (scoped eslint clean; tests 120/120; build green; dist carries
robots/sitemap/og/favicon + VI static meta). seoMeta({title,description,image?,noIndex?}) → router
head fn {meta} (verified vs router .d.ts); coinSeoMeta(coin) CMC-style VI sentence; __root defaults
w/ <HeadContent/>; noindex on private routes; lang=vi synced by i18n. Sitemap=static "/" only + TODO
(server-side coin URLs); og-default.svg shipped — PNG export = documented top TODO. Hero band live-
stats row on / with reserved omnibox slot. tsc/8-lint errors at report time were E1's in-flight
files.**

**E1 FE-features / E2 Passkeys / E3 Arch refactor — still running.**

### Wave 4 reports (cont.)

**ADM-002 — DONE (88/88 unit, 11/11 integration, FE 6 new tests; users-admin role; freeze/unfreeze/
force-logout with IAuditLog + Security notifications; Identity.Application → Notifications.Contracts
ref (legal); FE users page wired; hand-added schema entries — REGEN schema at integration; 6 prettier
warnings in features/trading/** to clean)**

**PublicApi — DONE + WIRED by orchestrator (52 unit; 18/18 integration after fix: unknown-symbol
errors switched from Error.NotFound to Validation → 400 w/ same codes Trading.PairNotFound /
PublicApi.UnknownSymbol; one earlier failure was demo-bot timing flake). /api/v1 live. Weighted Redis
rate limits + X-MBX-USED-WEIGHT-1M; listenKey lifecycle; docs/public-api.md (raw WS deferred,
documented). ORCHESTRATOR TODO: PublicApi references Trading.Application (handler reuse) — refactor
to ITradingOrdersApi in Trading.Contracts AFTER growth agent lands (it edits Trading), then add
"PublicApi" to ModuleBoundaryTests ModuleNames.**

**Wallet — DONE + WIRED by orchestrator (33/33 unit, 11/11 integration; migration InitialWallet;
wallet-admin role seeded; simulated custody full loop: networks/addresses/deposits w/ confirmations
+ self-serve simulate, withdrawals dual-approval + broadcast + settle, hourly reconciliation; ADR-
0007 appended). PINNED FE CONTRACT in report above (FE agent coding against it).**

**Growth (alerts/portfolio/convert) — still running (agent 425418f3). Wave4-FE (agent ff79d850:
wallet/portfolio/convert/alerts pages) — running against pins.**

### Wave 4 reports

**FE-recon — DONE (trading 43/43, full FE suite 99/99, build OK)**
- 9 real deltas fixed + live-verified: changePercent PERCENT scale (was fraction ×100 bug), timestamps
  ISO strings, candle openTime MS + volumeBase, PagedResult {items,totalCount}, enum camelCase
  ("stopLimit"/"partiallyFilled"/"cancelNewest", tif "postOnly"), fees in BPS, MyAssets flat fields,
  market orders must null tif/price/stopPrice (Trading.MarketOrderFields), UPPERCASE symbols (route
  param was lowercased), hub user events FLAT (no {order}/{trade} wrapper), TickerUpdated.stats no pair.
- api/types.ts now Schemas[...] aliases; http.ts deleted (typed client used). Remaining repo tsc
  failures at report time were ADM-002 agent's in-flight admin/users files (expected).

**Wallet / Growth / PublicApi / ADM-002 — still running.**

### Wave 3 Stage B reports

**C5 FE-terminal — DONE (lint/typecheck/86 tests/build green; 562 i18n keys parity)**
- /trade/$pair 4-zone responsive terminal (cmdk pair palette, flash price, fees hover, volume pane,
  6 intervals, live candle merge), virtualized book w/ cumulative depth bars + click-to-fill,
  buy/sell form (tick/step/minNotional via decimal.js, 25-100% sizing, stp advanced, reason-code
  mapping incl InsufficientFunds required-vs-available), orders strip (open/history/trades tabs,
  optimistic cancel), /assets (hide-small, est USD), header nav Trade/Assets.
- Hub: ExchangeFeedStore — pending buffers, ONE commit per rAF (100ms fallback), gap>1 freeze+resync
  via REST, pair-switch reset+reseed, user events invalidate queries. Idempotency key per gesture.
- **Integration reconciliation list (at schema regen)**: FE type names in features/trading/api/types.ts
  (TradingPair/TradingDepth/PairTicker/...), assumptions: changePct FRACTION, PublicTrade.timestamp
  unix MS vs Candle.time unix SEC, createdAt ISO, PagedResult {items,total}, "stop-limit" dash,
  reason-code list, hub payload casing; api/http.ts collapses into typed client post-regen.

**C3 BE-trading API — still running.**

### Wave 3 Stage A reports

**C2 BE-Engine — DONE (45/45 unit: 33 scenarios + seeded property tests; 2.5M cmd/s single pair
(50x gate); migration 20261111200650_InitialTrading; kill-9 recovery integration test written,
RUN AFTER ledger integration: dotnet test backend/tests/CoinBucket.IntegrationTests --filter
FullyQualifiedName~Trading)**
- WAL per pair (group commit) → apply → events out channel; snapshots 100k/60s/shutdown; replay
  never re-emits (deterministic trade ids: cmd-timestamp + FNV pair + counter). Host:
  TradingEngineHost singleton (RegisterPair, CaptureState). TIF GTC/IOC/FOK/PostOnly; STP 4 modes;
  stop-limit parked + cascade; amend-down keeps FIFO.
- **Contracts (Trading.Contracts)**: ICommandGateway.SubmitPlace/Cancel/AmendAsync → Result<
  EngineCommandAck(Pair, Sequence)>; PlaceOrderCommandDto(Pair, UserId, Side, Type, Tif, Quantity,
  Price?, StopPrice?, STP, OrderId?, ClientOrderId?, CommandId?); IEngineEventSink.HandleAsync(
  EngineEventBatch(Pair, Sequence, CommandTimestamp, EngineEventDto[])) — register BEFORE
  AddTradingModule to override NoOp; TradeExecutedDto(TradeId, Price, Quantity, Maker/TakerOrderId,
  AggressorSide, Maker/TakerUserId) + Accepted/Rejected/Updated/Canceled/Expired/StopTriggered DTOs;
  PairFilters(Pair, TickSize, StepSize, MinNotional); enums OrderSide/Type/Tif/Status/STP/Reject/
  CancelReason. Enum values snake_case in API via JsonStringEnumConverter.
- Deferred: price bands/circuit breaker (TRD-009 remainder — stage B), cancel-by-client-id (API
  layer), FsCheck core pkg pin (optional; seeded harness equivalent used).
- Wired by orchestrator: Api csproj + Program.cs (AddTradingModule + TradingDbContext migration),
  Api builds green.

**C1 BE-Ledger — still running** (engine agent saw mid-edit CS1503 in IntegrationTests — normal).

**B4a FE-account — DONE (lint/typecheck/50 tests/build green; all live endpoints, nothing mocked)**
- Routes account/{security,api-keys,kyc,notifications,profile,privacy} + shell w/ verification banner.
- 2FA card (QR+otpauth, recovery codes once, disable), sessions/login-history/anti-phishing cards,
  API keys (scope rules, secret-once modal, HMAC guide), KYC stepper (real POST /api/kyc/submit),
  notifications list+prefs (Security locked) + bell wired to /hubs/notifications (accessTokenFactory),
  profile form (applies language/currency/theme locally), privacy (export, closure danger zone).
- ui/ added: dialog, alert-dialog, tabs, switch, tooltip, select, checkbox, radio-group, alert,
  separator. lib: theme system-preference, signalr accessTokenFactory, format.dateTime.
- **Integration TODO for orchestrator (small)**: (1) JwtBearer: read access_token from query for
  /hubs/* so SignalR can use WebSockets (one OnMessageReceived line in IdentityModule JwtBearer
  config); (2) optional GET /api/auth/2fa/status {enabled} so FE can show real flag after refresh
  (FE currently renders "off" until 409 self-corrects).

**B4b FE-admin — DONE (37/37 tests incl. 12 new; lint/tsc clean in scope)**
- Routes: admin.tsx (layout+guard), admin/{index,audit,kyc/index,kyc/limits,users}. admin-shell =
  fixed overlay with body scroll lock (public chrome stays mounted, hidden) — ownership-safe choice.
- Live: audit verify/search/CSV (BOM), KYC queue+decision dialog (server-code mapped copy), limits
  matrix editor. Users page = honest "API not yet available" empty state (nothing faked).
- i18n admin.* additive both langs. Shared minimal additions: 5 DTO aliases + code? on ProblemDetails.
- **Note**: build fails ONLY in B4a's in-flight files (alert-dialog.tsx radix Alert export issue,
  account i18n/routes) — re-verify build after B4a lands.

**C1 BE-Ledger / C2 BE-Engine / B4a FE-account — still running.**

### WAVE 1 — INTEGRATED & COMMITTED (feat(p1) commit, 156 files +11.4k/-566; all suites green)

Integration work done by orchestrator: Redis OTel spans (pkg 1.20.1-beta.1, parameterless overload +
shared IConnectionMultiplexer via TryAddSingleton in ApiDefaults), RateLimitPolicies.AuthMail split
(3/min) + Identity mail endpoints switched, ApiFactory: Mailpit testcontainer + relaxed test limits
(+ fixed Testcontainers 4.16 API: DotNet.Testcontainers.{Builders,Containers}, ctor takes image,
no wait strategy), FE schema migration + live FX + emailConfirmed badge (integration agent), FE key
findings: TickerDto still sends *Usd names over SignalR (mergeTicker maps). 39/39 integration,
40+52 unit, 15 arch, FE all green.

### Wave 2 — LAUNCHED (3 backend agents parallel; frontend agents follow)

**B2 KYC+AUD — DONE (59+24 unit tests; migrations verified on scratch PG17 — append-only trigger
rejects UPDATE even for owner; ADR-0008-kyc-provider.md; 10 projects in slnx)**
- IAuditLog in BuildingBlocks.Application/Abstractions (AuditEntryInput, AuditActorType User/Admin/
  System); pg_advisory_xact_lock serialization; hash chain + AuditChainVerifier.
- Endpoints: GET /api/audit (search) + /verify + /export CSV; GET /api/account/data-export;
  POST /api/account/close {password, confirmation "CLOSE MY ACCOUNT"} → tombstone + event.
- Kyc: profile tiers/status, IKycProvider+Simulated (+HMAC webhook /api/kyc/webhook, dev simulate
  endpoint), kyc.kyc_limits seeded + admin GET/PUT + IKycApi.CheckLimitsAsync, review queue,
  ReverificationWorker. Events: KycStatusChanged(UserId,Tier,Status,Reason), UserAccountClosed(
  UserId,AnonymousId,ClosedAt).
- **Orchestrator wiring**: (1) Api csproj refs → Kyc/Audit/Notifications Infrastructure; (2)
  Program.cs AddAuditModule/AddKycModule/AddNotificationsModule + 3 MigrateDatabaseAsync; (3) wire
  real IAccountPasswordVerifier (currently DenyAll — needs IIdentityApi.VerifyPasswordAsync added to
  Identity.Contracts AFTER B1 finishes); (4) seed roles kyc-admin/audit-admin/audit-compliance in
  Identity + **JWT must carry role claims** (check JwtTokenService — after B1); (5) optional config
  Kyc:WebhookSecret/Recheck/Provider (code defaults fine).

**B3 NTF — DONE (32/32 unit; builds 0 warn; in slnx; migration AddNotifications; also added
ProjectReference Notifications.Infrastructure → IntegrationTests csproj for seeding)**
- Outbox email worker (visibility-timeout claim, backoff 30-240s ×5, locale at send time, VI/EN
  templates v1: Welcome/SecurityAlert/KycStatusChanged/PriceAlert, antiPhishingCode footer).
- REST: GET /api/notifications (page,pageSize,unreadOnly,unreadFirst), POST /{id}/read,
  POST /read-all, GET /unread-count. Hub /hubs/notifications (JWT): NotificationReceived(dto),
  UnreadCountChanged(int); dto {id,type,category,title,body,data,readAt,createdAt}.
- Prefs: GET/PUT /api/notifications/preferences {items:[{category,emailEnabled,inAppEnabled}]}
  (must cover all 4; Security locked → 400 Ntf.SecurityNotificationsRequired).
- Contracts INotificationsApi: SendEmailAsync(EmailNotificationRequest{UserId?,ToEmail,Category,
  Template,Locale?,DisplayName?,Title?,Body?,ActionUrl?,AntiPhishingCode?}), NotifyUserAsync(
  UserNotificationRequest{UserId,Type,Title,Body,Category,Data?}). Enqueue-only, never throws.
- **Wiring (orchestrator)**: Program.cs AddNotificationsModule + MigrateDatabaseAsync<Notifications
  DbContext> + Api csproj ProjectReference → Notifications.Infrastructure.

- B1 SEC (agent f98f9a1a): SEC-001..007 in Identity. Contracts to capture: 2FA login flow, API-key
  HMAC signing scheme (docs/api-keys.md), ApiKeyAuthDefaults.Scheme in Contracts.
- B2 KYC+AUD (agent 16b268ee): new Kyc + Audit modules, IAuditLog in BuildingBlocks, IKycApi,
  policies kyc-admin/audit-admin/audit-compliance (ROLE SEEDING = orchestrator TODO in Identity),
  UserAccountClosedIntegrationEvent.
- B3 NTF (agent aa534e37): Notifications module, outbox email (MailKit), /hubs/notifications,
  INotificationsApi, prefs with locked Security category.
- Orchestrator pre-added Kyc/Audit/Notifications to ModuleBoundaryTests.ModuleNames (agents told
  not to touch). Post-wave integration: Program.cs module wiring, Api csproj refs, role seeder,
  full build+tests, commit, then B4a (account pages) + B4b (admin portal) FE agents.

### Wave 1 agent reports

**A3 BE-Identity — DONE (Identity builds 0 warn; 40/40 unit; arch 15/15; 3 integration test files written not run)**
- ACC-003: IEmailSender+MailKitEmailSender (MailKit 5: TextFormat from MimeKit.Text); EmailTemplates
  VI-first bilingual; register sends verify email; emailConfirmed in UserDto everywhere. No hard block.
- ACC-004: forgot always-202-identical; reset = 200 no-tokens re-login; revokes all families; 30min
  token lifespan; single-use via UpdateSecurityStampAsync.
- ACC-005: Login replicates CheckPasswordSignInAsync semantics via UserManager (SignInManager banned
  in Application); lockout [LoggerMessage] evt 1101; LoginCommand.RemoteIp; new auth POSTs rate-limited.
- ACC-006: DisplayName/PreferredCurrency/Language/Theme/TimeZone on User; GET|PUT /api/auth/profile.
  Migration `AddUserProfilePreferences` (slnx: Identity.UnitTests added by agent).
- Contract: IIdentityApi.GetUserPreferencesAsync → UserPreferencesDto(PreferredCurrency, Language,
  Theme, TimeZone) lowercase strings.
- Config defaults: Email:Smtp:* (localhost:1025), Email:FrontendBaseUrl.
- **Orchestrator TODO from A3**: (a) ApiDefaults: split RateLimitPolicies.Auth — mail endpoints
  (forgot/resend) stricter (~3/min/IP) vs login/register (~10/min). (b) FE gen:api + use emailConfirmed.
  (c) Mailpit (done by A4 ✓).

**A4 BE-OBS/Infra — DONE (build 0/0, CSharpier clean)**
- OBS-001: Observability.cs — ASP.NET/HttpClient/Npgsql/runtime spans+metrics via OTLP; TraceContextEnricher
  (TraceId/SpanId in every log); SensitiveDataMaskingEnricher (emails masked, password/token/secret/etc
  redacted). /health/ready verified.
- FND-007: ci.yml new job `api-client` (service containers + simulated API + gen:api + git diff guard).
  **schema.d.ts regenerated CHANGED (+750/−36): currency fields renamed priceUsd→price etc. FE components
  (coin-table, global-stats-bar, coins.$slug) FAIL typecheck → INTEGRATION TASK: migrate FE to new schema.**
- FND-008: Api Dockerfile (non-root, healthcheck) + frontend Dockerfile (nginx-unprivileged, SPA+gzip) +
  deploy-staging.yml (GHCR, gated migrate→deploy, secrets documented: STAGING_HOST/SSH_USER/SSH_KEY/
  DATABASE/REDIS/JWT_SIGNING_KEY).
- Compose: Mailpit added (1025 smtp / 8025 ui). docs/runbooks/ 4 stubs.
- **Orchestrator TODO from A4**: (1) Redis spans: add OpenTelemetry.Instrumentation.StackExchangeRedis to
  Directory.Packages.props + Api csproj + IConnectionMultiplexer registration (steps in docs/runbooks/README.md;
  SE.Redis transitive is 2.7.27, 3.4.31 pin unused). (2) FE schema migration (above). (3) A2 WIP bug:
  ApplyRetentionAsync `INTERVAL '@p0 days'` → PostgresException 22007 (fix: make_interval(days=>@p0) or literal;
  check if A2 self-fixed at integration).

**A1 FE-Foundation — DONE (all checks green: lint/typecheck/25 tests/build; impeccable detect zero findings)**
- PRODUCT.md + DESIGN.md at repo root (assumptions labeled). Tokens Binance-anchored oklch, Be Vietnam Pro
  (static weights 400–700 via @fontsource/be-vietnam-pro — package.json +1 dep, authorized), themed
  selection/caret/scrollbars, flash 500ms w/ reduced-motion guard.
- i18n: src/lib/i18n/ (index.ts, vi.json SOURCE OF TRUTH, en.json, typed d.ts, key-parity test).
  Detector localStorage 'cb:lang' → navigator → 'vi'. Conventions documented in frontend/README.md
  (keys common.|nav.|footer.|market.|watchlist.|auth., money via useFormat(), tests via
  renderWithProviders with awaited findBy*).
- Currency: src/lib/currency.ts + useFormat()/useDisplayCurrency() — **STATIC FX_RATES snapshot
  ('2026-11', 26,300₫) → FOLLOW-UP: wire to live /api/market/fx once A2 Market agent lands** (also
  currency query param exists on A2's endpoints; FE conversion client-side via rates is acceptable).
- Shell: header lang+currency switchers + mobile hamburger; footer; Toaster in __root; skip-link.
- Fixed phantom @tanstack/router-devtools import → react-router-devtools.
- New ui component: dropdown-menu. Recommended: browser visual pass (deferred to integration — main agent).

### Baseline (start of night)
- Backend: NOT YET BUILT on this machine (no SDK at session start — installing).
- Frontend: deps installing; `npm run build` not yet run this session.
- Git: main @ e935815, working tree has untracked .agents/.claude/skills-lock.json (do not commit
  those unless user wants; they were pre-existing).
