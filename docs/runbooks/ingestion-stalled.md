# IngestionStalled — no new price ticks for > 5 minutes

- **Symptom:** market table shows stale prices / "last updated" badge old; alert `IngestionStalled` fires when
  `max(time)` in `market.price_ticks` is more than 5 minutes behind now.
- **Check:** API logs (Aspire Dashboard / log backend) for `MarketDataSyncService` — is the sync worker logging
  `LogSynced` lines, `LogSyncFailed` errors, or nothing at all?
- **Check:** if CoinGecko provider is active: provider errors, 429 rate limits or proxy/TLS failures in
  `System.Net.Http.HttpClient` logs. If Simulated: this should never fire — suspect the worker crashed.
- **Fix (provider rate-limited):** increase `MarketData:SyncIntervalSeconds` or lower `TopCoins` via config/env
  (`MarketData__SyncIntervalSeconds`), no redeploy needed for env-var config.
- **Fix (worker dead):** restart the API pods/instances; if it recurs, check for unhandled exceptions in logs and
  the failure handling in `MarketDataSyncWorker`.
- **Aftermath:** verify ticks resume (`select max(time) from market.price_ticks;`) and file an incident note if
  the gap exceeded 15 minutes (charts will have holes until MKT-004 backfill).
