# RedisDown — Redis unreachable / ready check failing

- **Symptom:** `GET /health/ready` reports the `redis` check unhealthy; HybridCache L2 and the SignalR backplane
  degrade (slower reads, cross-instance broadcasts missed).
- **Check:** `redis-cli ping` (or the managed Redis console) and Redis memory metrics — OOM kills evictions show
  as command latency first.
- **Fix (instance down):** restart Redis; AOF persistence (`appendonly yes` in dev) limits data loss. API pods
  reconnect on their own.
- **Fix (memory pressure):** raise `maxmemory`/tier size; verify the eviction policy suits cache usage.
- **Note:** the API stays *up* while Redis is down (HybridCache falls back to L1), so treat this as degraded, not
  down — but real-time ticker fan-out across replicas is broken until Redis returns.
- **Aftermath:** confirm `/health/ready` healthy and that SignalR clients reconnected (ticker updates resume).
