# Observability

How CoinBucket emits and ships logs, traces and metrics, where the dashboards live, and how to run the
self-hosted backend. Implementation: OBS-001 (logs/traces) and OBS-002 (metrics, dashboards, frontend errors).

## What the API emits

The API uses Serilog for structured logs and OpenTelemetry for traces and metrics. Both export over
OTLP gRPC when `OTEL_EXPORTER_OTLP_ENDPOINT` is set; in Development the endpoint defaults to
`http://localhost:4317` (the Aspire Dashboard from `docker-compose.yml`).

- Service name: `coinbucket-api`.
- Every log event carries `TraceId` and `SpanId`; email-like values are masked and secret-named
  properties are redacted before any sink sees them.
- Traces cover ASP.NET Core requests (including SignalR hub invocations), HttpClient, EF Core/Npgsql,
  Redis and email sending.

### Custom instruments

| Meter | Instrument | Type | Meaning |
|---|---|---|---|
| `CoinBucket.Market` | `coinbucket.market.ingestion.lag` | gauge (s) | Seconds since the last successful sync. No sample until the first success. |
| `CoinBucket.Market` | `coinbucket.market.provider.errors` | counter | Failed provider calls and empty top-coins feeds. |
| `CoinBucket.Market` | `coinbucket.market.sync.duration` | histogram (s) | Duration of one sync cycle (provider + persist + publish). |
| `CoinBucket.Market` | `coinbucket.market.sync.coins` | counter | Quotes persisted by successful sync cycles. |
| `CoinBucket.SignalR` | `coinbucket.signalr.connections` | gauge, tag `hub` | Active connections for `MarketHub`, `NotificationsHub` and `ExchangeHub`. |

Prometheus normalizes the names: dots become underscores, counters get `_total`, and the `s` unit
becomes `_seconds` (histograms also get `_bucket`). Use these names in queries:

- `coinbucket_market_ingestion_lag_seconds`
- `coinbucket_market_provider_errors_total`
- `coinbucket_market_sync_duration_seconds_bucket`
- `coinbucket_market_sync_coins_total`
- `coinbucket_signalr_connections{hub="MarketHub"}`

## Run the self-hosted backend

`deploy/observability/docker-compose.yml` runs `grafana/otel-lgtm`: one container with the OTLP
collector (gRPC `4317`, HTTP `4318`), Prometheus, Tempo, Loki and Grafana. The dashboard
**CoinBucket - API, ingestion & realtime** is provisioned automatically and set as the home dashboard.

PowerShell:

```powershell
$env:GRAFANA_ADMIN_PASSWORD = 'change-me'
docker compose -f deploy/observability/docker-compose.yml up -d
$env:OTEL_EXPORTER_OTLP_ENDPOINT = 'http://localhost:4317'
dotnet run --project backend/src/Api/CoinBucket.Api --launch-profile simulated
```

Linux/macOS:

```bash
GRAFANA_ADMIN_PASSWORD='change-me' docker compose -f deploy/observability/docker-compose.yml up -d
OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:4317 \
  dotnet run --project backend/src/Api/CoinBucket.Api --launch-profile simulated
```

Open <http://localhost:3000> and sign in as `admin` with the password above. The dashboard shows:

- API 5xx error rate and request rate by route/status (RED metrics).
- p95 latency by route.
- Market ingestion lag, provider error rate, sync p95 and coins ingested per second.
- SignalR connections by hub.

For staging/production, point the API at the collector (`OTEL_EXPORTER_OTLP_ENDPOINT`) and keep the
stack on a private network behind SSO. `grafana/otel-lgtm` is intended for staging/demo use; for
production, prefer Grafana Cloud or a hardened split Prometheus/Tempo/Loki deployment, pin image
tags, set retention, and back up the volume.

## Frontend error tracking (Sentry)

`src/lib/sentry.ts` initializes `@sentry/react` only when a DSN is present. The SDK is configured to
keep PII out of events: user info, cookies, HTTP headers/bodies, stack-frame locals and auth query
parameters are not collected.

| Variable | Purpose |
|---|---|
| `VITE_SENTRY_DSN` | Public, write-only Sentry DSN. Empty disables tracking. |
| `VITE_APP_ENV` | Environment tag (`development`, `staging`, `production`). |
| `VITE_APP_RELEASE` | Release tag; the staging workflow passes `github.sha`. |

Vite inlines these at build time. Locally, copy `frontend/.env.example` to `.env.local`. The frontend
Dockerfile accepts them as build args, and `.github/workflows/deploy-staging.yml` passes
`VITE_SENTRY_DSN` (repository variable) plus `VITE_APP_ENV=staging` and `VITE_APP_RELEASE=<sha>`.

Verify in staging by triggering an error and checking that the Sentry event carries the expected
`environment` and `release` tags.

## Related

- `docs/security.md` - what must never be logged or sent to a third party.
- OBS-003 (backlog) - alert rules and on-call runbooks built on these metrics.
