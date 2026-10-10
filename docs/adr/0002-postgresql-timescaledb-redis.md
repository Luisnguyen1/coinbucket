# 0002. PostgreSQL + TimescaleDB + Redis

- **Status:** Accepted
- **Date:** 2026-10-10

## Context

We need a reliable transactional store (users, orders, ledger — strong consistency and ACID are mandatory for money), efficient time-series storage for prices/candles (millions of ticks), a fast shared cache, and a backplane for real-time fan-out across API instances.

## Decision

- **PostgreSQL 17** as the system of record, accessed through **EF Core 10 (Npgsql)**. One schema per module.
- **TimescaleDB** extension in the same cluster for time-series: `market.price_ticks` is a hypertable; candles are computed with `time_bucket`, later served from continuous aggregates with compression and retention policies.
- **Redis** for: HybridCache L2 (tag-based invalidation), SignalR backplane, distributed locks/leader election, rate limiting, idempotency keys. Redis is never the source of truth for balances.
- Local development uses the `timescale/timescaledb` (pg17) and `redis` Docker images; integration tests use the same images through Testcontainers.

## Consequences

- ✅ One database technology for relational + time-series; joins between coins and ticks are trivial.
- ✅ Mature tooling and managed offerings. Note: not every managed Postgres ships the Timescale extension — pick hosting accordingly (Timescale Cloud, self-managed, or a provider that supports it).
- ⚠️ Hypertable primary keys must include the time column; EF Core migrations need raw SQL for `create_hypertable`, continuous aggregates and policies.
- ⚠️ Very high-frequency exchange data (order book diffs) should not be written row-by-row to Postgres; the matching engine keeps its own command log (ADR-0006).

## Alternatives considered

- **SQL Server** — solid, but licensing cost and no native time-series equivalent to Timescale.
- **Separate time-series DB (InfluxDB, ClickHouse)** — powerful for analytics; may be added later for reporting, but one more system to operate now.
- **Valkey** instead of Redis — protocol compatible; can be swapped without code changes if licensing matters for the chosen hosting.
