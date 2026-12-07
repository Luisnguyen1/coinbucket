# Getting Started

This guide gets CoinBucket running on your machine in about 10 minutes.

## Prerequisites

| Tool | Version | Check |
|---|---|---|
| .NET SDK | 10.x (pinned in `global.json`) | `dotnet --list-sdks` |
| Node.js | 22 LTS (npm 10+) | `node --version` |
| Docker | Docker Desktop / Engine with Compose v2 | `docker compose version` |
| Git | any recent | `git --version` |
| GitHub CLI *(optional)* | 2.x | `gh --version` |

Recommended editors: Visual Studio 2022 17.14+ / JetBrains Rider / VS Code with the C# Dev Kit, ESLint, Prettier and Tailwind CSS IntelliSense extensions.

## 1. Clone and start the infrastructure

```bash
git clone https://github.com/<owner>/coinbucket.git
cd coinbucket
docker compose up -d
docker compose ps        # wait until every service is "healthy"
```

| Service | URL / port | Credentials |
|---|---|---|
| PostgreSQL 17 + TimescaleDB | `localhost:5432`, database `coinbucket` | see `docker-compose.yml` (dev-only defaults) |
| Redis | `localhost:6379` | none (dev) |
| Aspire Dashboard (logs, traces, metrics) | http://localhost:18888 | none (dev, anonymous) |
| Mailpit (dev SMTP catch-all + web UI) | SMTP `localhost:1025`, UI http://localhost:8025 | none (dev) |

Emails sent while developing (verification, password reset) go to Mailpit instead of the internet: point your SMTP
settings at `localhost:1025` and read the messages in the web UI at http://localhost:8025.

## 2. Run the backend

```bash
dotnet tool restore                                  # CSharpier and other local tools
dotnet run --project backend/src/Api/CoinBucket.Api
```

- API: http://localhost:5080
- API reference (Scalar): http://localhost:5080/scalar
- OpenAPI document: http://localhost:5080/openapi/v1.json
- Health: http://localhost:5080/health and http://localhost:5080/health/ready

In `Development`, EF Core migrations for every module are applied at startup and the market sync worker starts filling the database.

## 3. Run the frontend

```bash
cd frontend
npm install
npm run dev
```

Open http://localhost:5173. The Vite dev server proxies `/api` and `/hubs` to `http://localhost:5080`, so cookies and WebSockets work on the same origin.

## Market data provider

Set `MarketData:Provider` to choose where prices come from:

| Value | Use when |
|---|---|
| `CoinGecko` | You want real prices. Needs internet access to `api.coingecko.com`; the public API has strict rate limits |
| `Simulated` | You are offline, behind a restrictive proxy, running tests, or want fast and deterministic data. It generates random-walk prices and seeds history |

Override it without editing tracked files:

```bash
# per run (environment variable; double underscore = section separator)
MarketData__Provider=Simulated dotnet run --project backend/src/Api/CoinBucket.Api   # bash
$env:MarketData__Provider="Simulated"; dotnet run --project backend/src/Api/CoinBucket.Api   # PowerShell

# or persist it for your machine with user secrets
dotnet user-secrets --project backend/src/Api/CoinBucket.Api set "MarketData:Provider" "Simulated"
```

Other `MarketData` settings, such as `SyncIntervalSeconds` and `TopCoins`, live in `appsettings.json`.

## KYC (development)

KYC uses a pluggable provider (`Kyc:Provider`). In development the default is `Fake` (`appsettings.Development.json`), which never calls external services.

- Start a verification: `POST /api/kyc/verifications` with `{ "targetTier": "Tier1" }` (requires verified email). The response includes an SDK access token.
- Refresh token: `POST /api/kyc/verifications/current/access-token`.
- Simulate provider decision (dev, Fake only): `POST /api/kyc/dev/simulate-review` with `{ "verificationId": "...", "answer": "GREEN"|"RED", "rejectType": "FINAL"|"RETRY" }`. This runs the same processing pipeline as a webhook.

### Sumsub webhook (KYC-002-BE2)

Endpoint: `POST https://<host>/api/kyc/webhooks/sumsub` (`AllowAnonymous`, signature-authenticated, excluded from OpenAPI).

Configure in Sumsub dashboard:

1. Webhook URL: `https://<host>/api/kyc/webhooks/sumsub`
2. Algorithm: `HMAC_SHA256_HEX` (recommended; SHA512 also accepted; SHA1 only if `Kyc:Sumsub:AllowSha1Webhooks=true`).
3. Secret: set the same value in `Kyc:Sumsub:WebhookSecretKey` (user-secrets/env var, never in git).

Local testing with Fake provider: use `POST /api/kyc/dev/simulate-review` (Development + `Kyc:Provider=Fake`) to drive the same status pipeline. No Sumsub account or secrets needed.

Security notes: webhook verification uses raw-body HMAC with constant-time compare; duplicate deliveries are idempotent by SHA-256 event key; webhook payloads/images are never stored.

## Secrets and local configuration

Never commit secrets. Use **user secrets** for anything personal or sensitive:

```bash
cd backend/src/Api/CoinBucket.Api
dotnet user-secrets set "Jwt:SigningKey" "<a long random value>"
dotnet user-secrets set "MarketData:CoinGecko:ApiKey" "<your demo key>"
dotnet user-secrets list
```

Deployed environments read configuration from environment variables and a secret store. See `FND-008` in the backlog.

## Common tasks

| Task | Command |
|---|---|
| Build backend | `dotnet build backend/CoinBucket.slnx` |
| Run all backend tests (Docker must be running for integration tests) | `dotnet test backend/CoinBucket.slnx` |
| Format C# | `dotnet csharpier format backend` |
| Add an EF Core migration | `dotnet ef migrations add <Name> --project backend/src/Modules/<Module>/CoinBucket.Modules.<Module>.Infrastructure --startup-project backend/src/Api/CoinBucket.Api --context <Module>DbContext` |
| Frontend lint / format / typecheck / test / build | `npm run lint` · `npm run format` · `npm run typecheck` · `npm run test` · `npm run build` (in `frontend/`) |
| Stop infrastructure | `docker compose down` (add `-v` to delete data) |

`dotnet ef` needs the EF Core tool: `dotnet tool install --global dotnet-ef`, unless it is already in the local tool manifest.

## Troubleshooting

| Symptom | Fix |
|---|---|
| `Connection refused` to Postgres or Redis | `docker compose ps`; make sure the containers are healthy and ports 5432 and 6379 are free (stop any local Postgres or Redis service) |
| `function create_hypertable does not exist` | You are using a plain Postgres image or database. Use the `timescale/timescaledb` image from `docker-compose.yml` |
| Market table stays empty | Check the API logs or Aspire Dashboard for provider errors. CoinGecko may be rate-limited or blocked by a proxy; switch to `Simulated` |
| CoinGecko `429 Too Many Requests` | Increase `MarketData:SyncIntervalSeconds`, lower `TopCoins`, or add a free demo API key |
| Corporate proxy / TLS errors for NuGet, npm or CoinGecko | Configure `HTTPS_PROXY`/`HTTP_PROXY` and npm `proxy` settings, and trust the corporate root CA. Use `Simulated` for market data |
| Integration tests fail with Docker errors | Start Docker Desktop. Testcontainers needs a running Docker daemon |
| `Docker socket mount denied ... testcontainers/ryuk` | Docker Desktop has Enhanced Container Isolation on (company policy). Set `TESTCONTAINERS_RYUK_DISABLED=true` for your user; containers are still removed when the tests finish normally |
| Frontend gets 401 on every call | The access token expired and refresh failed. Log in again; check that the API runs on port 5080 so the proxy works |
| Port 5080 or 5173 already in use | Change `applicationUrl` in `backend/src/Api/CoinBucket.Api/Properties/launchSettings.json`, or Vite's `server.port`, and update the Vite proxy target |
| CSharpier check fails in CI | Run `dotnet csharpier format backend` and commit |

Next: read [architecture.md](./architecture.md) and [contributing.md](./contributing.md), then pick an issue from the board.
