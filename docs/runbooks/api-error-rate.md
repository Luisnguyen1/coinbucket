# ApiErrorRateHigh — HTTP 5xx rate > 2% over 5 minutes

- **Symptom:** alert `ApiErrorRateHigh` fires; users see 500 problem-details responses.
- **Check:** filter logs for the Serilog request-completion events with status 5xx and take the `TraceId` to the
  trace backend — find which endpoint (path) dominates.
- **Check:** unhandled exceptions land as `"Unhandled exception for {Method} {Path}"` (Error level, with
  exception) — correlate those with deployments and load.
- **Fix (recent deploy):** roll back to the previous image tag; the deploy workflow pins images by commit SHA.
- **Fix (dependency):** if traces show slow/failing Npgsql or Redis spans (or health checks degrade), switch to
  the matching dependency runbook (postgres-down / redis-down).
- **Fix (load):** scale API replicas; the app is stateless apart from Redis/Postgres.
- **Aftermath:** capture one failing `TraceId` in the incident ticket for the post-mortem.
