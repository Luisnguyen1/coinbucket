# PostgresDown — database unreachable / ready check failing

- **Symptom:** `GET /health/ready` reports the `postgres` check unhealthy; API requests fail with 500s; logs show
  Npgsql connection/timeout exceptions.
- **Check:** infrastructure console (managed DB metrics or `docker compose ps postgres` locally) — is the
  container/instance up, and is disk full?
- **Check:** connection limits — `too many clients` in Npgsql errors means a connection leak or undersized pool.
- **Fix (instance down):** restart/restore the database instance; the API reconnects automatically (pooled
  connections retry) — no app restart required unless pools are wedged.
- **Fix (disk full):** extend storage; Timescale compression/retention (MKT-006) is the long-term fix.
- **Aftermath:** if the DB was restarted, confirm migrations are consistent and `/health/ready` returns healthy
  before closing the alert.
