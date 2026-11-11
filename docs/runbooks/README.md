# Runbooks

Operational runbooks for CoinBucket, one file per alert. Each runbook follows the same shape:
**Symptom → Check → Fix**, so an on-call engineer can act without reading the whole repo.

These are stubs for OBS-003 ("each alert links to a runbook"). The alerts themselves are defined
with the production metrics backend chosen in OBS-002 (Grafana/Prometheus or a SaaS); once that
backend exists, wire the alert notification to link to the runbook file here.

## Planned alerts

| Alert | Condition (draft) | Runbook |
|---|---|---|
| IngestionStalled | No new `market.price_ticks` row for > 5 min | [ingestion-stalled.md](./ingestion-stalled.md) |
| ApiErrorRateHigh | HTTP 5xx rate > 2% over 5 min (per endpoint rollup) | [api-error-rate.md](./api-error-rate.md) |
| PostgresDown | `/health/ready` reports the `postgres` check failing, or the DB is unreachable | [postgres-down.md](./postgres-down.md) |
| RedisDown | `/health/ready` reports the `redis` check failing, or the DB is unreachable | [redis-down.md](./redis-down.md) |

## Notes for whoever builds OBS-002/003

- Readiness of Postgres and Redis is already exposed by the API at `GET /health/ready`
  (checks tagged `ready`); liveness is `GET /health`.
- Ingestion lag can be derived from `market.price_ticks` max timestamp vs now (per TimescaleDB),
  or from the sync worker's last success log (`MarketDataSyncService` logs each sync).
- Every request log line carries `TraceId`/`SpanId` (W3C), so a dashboard trace link can deep-link
  into the trace backend.
- **Redis spans:** the app currently resolves StackExchange.Redis 2.7.27 transitively, which has no
  built-in tracing. To get Redis command spans, reference `OpenTelemetry.Instrumentation.StackExchangeRedis`
  in `Directory.Packages.props` + the API csproj and register a shared `IConnectionMultiplexer` in
  `ApiDefaults.cs` (call `.AddRedisInstrumentation()`); the trace source
  `OpenTelemetry.Instrumentation.StackExchangeRedis` is already registered in
  `backend/src/Api/CoinBucket.Api/Extensions/Observability.cs`.

## Stubs

See the linked `.md` files above — each contains the 5–10 line Symptom/Check/Fix skeleton.
