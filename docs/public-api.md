# Public API v1 — REST + Streams / API công khai v1

EPIC-API · API-001/002/003. Binance-convention programmatic access to CoinBucket for algo traders:
REST under `/api/v1`, HMAC-signed requests with API keys, weighted rate limits, and a documented
streaming bridge. **VI+EN**: each section is English first, Vietnamese after the `VI>` marker.

EPIC-API · API-001/002/003. Truy cập lập trình theo quy ước Binance cho trader thuật toán: REST tại
`/api/v1`, yêu cầu ký HMAC bằng API key, giới hạn tốc độ theo trọng số, và cầu nối streaming được
tài liệu hóa.

## Contents / Mục lục

1. [Base URL & conventions](#1-base-url--conventions)
2. [Authentication — HMAC signing](#2-authentication--hmac-signing)
3. [Rate limits & request weights](#3-rate-limits--request-weights)
4. [Public market data endpoints](#4-public-market-data-endpoints)
5. [Authenticated read endpoints (`api_read`)](#5-authenticated-read-endpoints)
6. [Trading endpoints (`api_trade`)](#6-trading-endpoints)
7. [User data stream — listen keys](#7-user-data-stream--listen-keys)
8. [Streams (SignalR bridge)](#8-streams-signalr-bridge)
9. [Error codes](#9-error-codes)
10. [Roadmap / deferred](#10-roadmap--deferred)

---

## 1. Base URL & conventions

- Base: `https://<host>/api/v1` (dev: `http://localhost:5080/api/v1`). OpenAPI at `/openapi/v1.json`, interactive docs at `/scalar`.
- All responses are JSON, camelCase. **Every amount, price and quantity is a decimal string** (e.g. `"0.00123400"`), never a JSON number — exact decimals per ADR-0005.
- Timestamps are epoch **milliseconds**.
- Order ids, trade ids and client order ids: ids are GUID strings (our engine mints GUIDs; Binance's int64 ids do not exist here).
- `symbol` is the pair symbol, e.g. `BTCUSDT`. Uppercase; lowercase accepted and normalized.

VI> Địa chỉ gốc: `https://<host>/api/v1` (dev: `http://localhost:5080/api/v1`). OpenAPI tại `/openapi/v1.json`, tài liệu tương tác tại `/scalar`. Mọi phản hồi là JSON camelCase. **Mọi số tiền/giá/số lượng là chuỗi thập phân** (không bao giờ là số JSON) theo ADR-0005. Thời gian tính bằng mili-giây epoch. Id đơn/lệnh là chuỗi GUID. `symbol` là mã cặp, ví dụ `BTCUSDT`.

## 2. Authentication — HMAC signing

Identical to the API-key contract in [api-keys.md](api-keys.md) — summary:

1. Create a key in security settings: `POST /api/auth/api-keys` (browser session) with `scopes: ["read","trade"]`. The `secret` is shown **once**.
2. Sign every authenticated request with three headers:

| Header | Value |
|---|---|
| `X-API-KEY` | public key id (`cbk_…`) |
| `X-TIMESTAMP` | milliseconds since Unix epoch |
| `X-SIGNATURE` | lowercase hex HMAC-SHA256 of the canonical string |

Canonical string:

```text
{timestamp}\n{METHOD}\n{pathAndQuery}\n{sha256Hex(body)}
```

- `pathAndQuery` exactly as sent, e.g. `/api/v1/depth?symbol=BTCUSDT&limit=20`.
- Empty body (GET/DELETE): SHA-256 of `""` = `e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855`.
- Receive window: `|serverNow − X-TIMESTAMP| ≤ 5000 ms` → outside: `401`.
- Scopes map to policies: `read → api_read`, `trade → api_trade`, `withdraw → api_withdraw`. Enforcement per endpoint is listed in sections 5–7.
- Sync your clock from `GET /api/v1/time` before signing.

VI> Ký yêu cầu giống hệt hợp đồng trong `docs/api-keys.md`: ba header `X-API-KEY`, `X-TIMESTAMP` (ms), `X-SIGNATURE` = HMAC-SHA256 hex chữ thường của `{timestamp}\n{METHOD}\n{pathAndQuery}\n{sha256Hex(body)}`. Cửa sổ thời gian ±5000 ms, ngoài cửa sổ trả 401. Scope `read`/`trade`/`withdraw` ứng với chính sách `api_read`/`api_trade`/`api_withdraw`. Đồng bộ đồng hồ bằng `GET /api/v1/time` trước khi ký.

## 3. Rate limits & request weights

Redis-backed, fixed 60-second windows, Binance-convention weights:

| Budget / Ngân sách | Default | Keyed by |
|---|---|---|
| Anonymous requests | **1200 weight/min** | client IP |
| API-key requests | **6000 weight/min** | API key id (`X-API-KEY`) |

- Every `/api/v1` response carries `X-MBX-USED-WEIGHT-1M`: the weight consumed in the current minute (a 418 block carries only `Retry-After`).
- Over budget → `429` + `Retry-After` (seconds to window end) + `X-MBX-USED-WEIGHT-1M`.
- A third `429` within 10 minutes → **418** block for 2 minutes (repeat offender).
- Requests that carry `X-API-KEY` always burn the *key's* budget — even when the signature fails (brute-forcing a key spends the attacker's own budget).

### Weight table / Bảng trọng số

| Endpoint | Weight |
|---|---|
| `GET /api/v1/ping` | 1 |
| `GET /api/v1/time` | 1 |
| `GET /api/v1/exchangeInfo` | 10 |
| `GET /api/v1/depth` | 10 (limit ≤ 50) · 25 (limit = 100) |
| `GET /api/v1/trades` | 10 |
| `GET /api/v1/ticker/24hr` | 2 (one symbol) · 40 (all symbols) |
| `GET /api/v1/klines` | 2 |
| `GET /api/v1/account` | 10 |
| `GET /api/v1/ticker/price` | 2 (with `symbols=`) · 4 (all) |
| `GET /api/v1/openOrders` | 3 |
| `GET /api/v1/historyOrders` | 10 |
| `GET /api/v1/myTrades` | 10 |
| `POST /api/v1/order` | 1 |
| `DELETE /api/v1/order` | 1 |
| `DELETE /api/v1/openOrders` | 10 |
| `POST/PUT/DELETE /api/v1/userDataStream` | 1 each |

Limits are configurable (`PublicApi:RateLimiting:IpWeightPerMinute` / `KeyWeightPerMinute`).

VI> Giới hạn theo trọng số trên cửa sổ 60 giây (Redis): ẩn danh 1200/phút theo IP, có API key 6000/phút theo key. Mọi phản hồi `/api/v1` kèm header `X-MBX-USED-WEIGHT-1M` (riêng khối 418 chỉ có `Retry-After`). Vượt hạn mức → 429 + `Retry-After`; lặp lại lần thứ 3 trong 10 phút → chặn 418 trong 2 phút. Yêu cầu có `X-API-KEY` luôn trừ ngân sách của key đó, kể cả khi chữ ký sai.

## 4. Public market data endpoints

No authentication (IP rate limits apply).

### GET /api/v1/ping → `{}` (weight 1)
### GET /api/v1/time → `{ "serverTime": 1762… }` (weight 1)
### GET /api/v1/exchangeInfo (weight 10)

```json
{
  "symbols": [
    {
      "symbol": "BTCUSDT",
      "status": "TRADING",
      "baseAsset": "BTC",
      "quoteAsset": "USDT",
      "tickSize": "0.01",
      "stepSize": "0.0001",
      "minNotional": "10",
      "permissions": ["SPOT"]
    }
  ]
}
```

`status`: `TRADING` or `HALT`. Filters are strings: price must be an exact multiple of `tickSize`, quantity of `stepSize`, and `price × quantity ≥ minNotional`.

### GET /api/v1/depth?symbol=BTCUSDT&limit=20 (weight 10/25)

`limit` ∈ `5 | 10 | 20 | 50 | 100` (default 100). Bids descend, asks ascend; entries are `[price, qty]` strings. `lastUpdateId` is the engine's last applied sequence — a gap of more than 1 between two snapshots means you missed an update: refetch.

```json
{ "lastUpdateId": 1041, "bids": [["60000.00","0.5"], …], "asks": [["60010.00","0.25"], …] }
```

### GET /api/v1/trades?symbol=BTCUSDT&limit=100 (weight 10)

`limit` 1–500, default 100. Newest first. `id` is the engine trade id (GUID string); `isBuyerMaker` follows Binance semantics (`true` = the aggressor was the seller).

```json
[ { "id": "0193…", "price": "60000.00", "qty": "0.001", "isBuyerMaker": false, "time": 1762867200123 } ]
```

### GET /api/v1/ticker/24hr?symbol=BTCUSDT (weight 2; 40 for all symbols when omitted)

Single object with `symbol`, a symbol without trades yet reports `null` prices and `"0"` volumes; omitting `symbol` returns an array over **all** symbols:

```json
{ "symbol": "BTCUSDT", "lastPrice": "60000.00", "priceChangePercent": "1.25", "highPrice": "61000.00",
  "lowPrice": "59000.00", "volume": "12.5", "quoteVolume": "750000.00", "bidPrice": "59999.00", "askPrice": "60001.00" }
```

### GET /api/v1/klines?symbol=BTCUSDT&interval=1m&limit=100 (weight 2)

`interval` ∈ `1m | 5m | 15m | 1h | 4h | 1d`; `limit` 1–500 (default 100). Binance array-of-arrays with **7 elements** (numbers as strings, like Binance):

```json
[ [1762867200000, "60000.00", "60100.00", "59900.00", "60050.00", "1.25", 1762867259999], … ]
```

`closeTime` = `openTime + interval − 1 ms`. Buckets with no trades are absent (sparse), and the trailing Binance columns (quote volume, trade count, taker volumes) are **not emitted** — they are not tracked yet (see roadmap).

VI> Các endpoint thị trường công khai (không cần xác thực, giới hạn theo IP): `ping`, `time`, `exchangeInfo` (danh sách cặp + bộ lọc tick/step/minNotional), `depth` (5–100 mức, bids giảm dần/asks tăng dần, `lastUpdateId` = sequence cuối của engine), `trades` (≤500 lệnh khớp mới nhất), `ticker/24hr` (một symbol hoặc tất cả), `klines` (mảng con 7 phần tử `[openTime, open, high, low, close, volume, closeTime]`, số dạng chuỗi; bucket không có lệnh khớp thì bỏ trống; chưa có cột quote-volume của Binance — xem lộ trình).

## 5. Authenticated read endpoints

All require a valid signature and the **`api_read`** scope (`401` bad signature/stale timestamp, `403` valid key without the scope).

### GET /api/v1/account (weight 10)

```json
{ "balances": [ { "asset": "BTC", "free": "1.5000", "locked": "0.2500" } ] }
```

From the double-entry ledger: `free` = available, `locked` = reserved by open orders.

### GET /api/v1/openOrders?symbol=BTCUSDT (weight 3)

All open orders (optionally one symbol). Order report shape (also returned by history):

```json
{ "symbol": "BTCUSDT", "orderId": "0193…", "clientOrderId": "bot-1", "price": "60000.00", "stopPrice": "0",
  "origQty": "0.001", "executedQty": "0", "cumulativeQuoteQty": "0", "status": "NEW", "type": "LIMIT",
  "side": "BUY", "timeInForce": "GTC", "time": 1762…, "updateTime": 1762… }
```

Deviations: `orderId` is a GUID string; market orders carry `price: "0"`; `status` adds `PENDING_TRIGGER` (a resting stop-limit waiting for its trigger — Binance's `NEW` for stops); `type` uses `STOP_LIMIT` (Binance: `STOP_LOSS_LIMIT`).

### GET /api/v1/historyOrders?symbol=&page=1 (weight 10)

Closed orders (filled/canceled/rejected/expired), newest first, 20 per page. The total row count is in the `X-CBK-Total-Count` response header (Binance has no paging on this route — we do, hence the header).

### GET /api/v1/myTrades?symbol=&page=1 (weight 10)

```json
[ { "id": "0193…", "orderId": "0193…", "price": "60000.00", "qty": "0.001", "quoteQty": "60.00",
    "commission": "0.00006", "commissionAsset": "BTC", "time": 1762…, "isBuyerMaker": false, "isBestMatch": true } ]
```

Your fills, newest first, 20/page, `X-CBK-Total-Count` header. `commission` is the settled maker/taker fee (`0` until settlement completes). `quoteQty` = price × qty.

### GET /api/v1/ticker/price?symbols=BTCUSDT,ETHUSDT (weight 2; 4 for all)

`[{ "symbol": "BTCUSDT", "price": "60000.00" }]` — comma-separated `symbols` (Binance sends a JSON array in the URL; we take the simpler CSV form). Falls back to best bid/ask until the first trade prints.

VI> Các endpoint đọc cần chữ ký hợp lệ + scope `api_read` (401 sai chữ ký/thời gian, 403 thiếu scope): `account` (số dư free/locked từ ledger), `openOrders` (trọng số 3; `orderId` là GUID, thêm trạng thái `PENDING_TRIGGER` và loại `STOP_LIMIT`), `historyOrders`/`myTrades` (phân trang 20/trang, tổng số dòng ở header `X-CBK-Total-Count`), `ticker/price` (nhận `symbols=BTCUSDT,ETHUSDT` dạng CSV).

## 6. Trading endpoints

Require the **`api_trade`** scope. They delegate 1:1 to the same use cases as the web exchange (pair filters → ledger lock → durable matching-engine submit), so error codes and lock behavior are identical.

### POST /api/v1/order (weight 1)

```json
{ "symbol": "BTCUSDT", "side": "BUY", "type": "LIMIT", "quantity": "0.001",
  "price": "60000.00", "timeInForce": "GTC", "newClientOrderId": "bot-1" }
```

- `side`: `BUY | SELL`; `type`: `LIMIT | MARKET | STOP_LIMIT` (stop-limit also needs `stopPrice`); `timeInForce`: `GTC | IOC | FOK` (defaults to `GTC` for limit types; market orders take neither price nor timeInForce).
- `quantity`/`price`/`stopPrice` are decimal strings, exact multiples of the pair's `stepSize`/`tickSize`.
- Response **202**: `{ "symbol": "BTCUSDT", "orderId": "0193…", "clientOrderId": "bot-1", "status": "NEW" }` — or `"status": "REJECTED"` with `"reason"` when the engine rejected it synchronously (e.g. `minNotional`, `priceBandExceeded`).
- Order rejection reasons are Binance-style codes documented in section 9.

### DELETE /api/v1/order?symbol=BTCUSDT&orderId=0193… (weight 1)

`symbol` is accepted for compatibility; the GUID `orderId` identifies the order (owner-checked). **202** `{ "symbol", "orderId", "clientOrderId", "status" }`.

### DELETE /api/v1/openOrders?symbol=BTCUSDT (weight 10)

Cancels every open order (optionally one symbol; max 200 per call). **202** `{ "requested": 2, "orderIds": ["0193…", "0193…"] }` — final per-order states arrive on the user stream.

VI> Endpoint giao dịch cần scope `api_trade`, đi thẳng vào đúng use case của sàn web (bộ lọc cặp → khóa quỹ qua ledger → gửi bền vững vào matching engine): `POST /api/v1/order` (side BUY|SELL, type LIMIT|MARKET|STOP_LIMIT, timeInForce GTC mặc định cho lệnh limit; 202 trả `orderId` GUID + `status NEW/REJECTED` kèm `reason`), `DELETE /api/v1/order?orderId=` (hủy một lệnh), `DELETE /api/v1/openOrders?symbol=` (hủy tất cả, tối đa 200 lệnh/lần).

## 7. User data stream — listen keys

Binance-convention listen-key lifecycle (each call weight 1). The key is bound to the API key's user, is **shown once**, lives 24 hours with a sliding expiry (keepalive extends), and only its SHA-256 is stored.

| Method & path | Auth | Effect |
|---|---|---|
| `POST /api/v1/userDataStream` | any valid API key (any scope) | → `200 { "listenKey": "cbk_listen_…" }` |
| `PUT /api/v1/userDataStream?listenKey=…` | listen key itself | extends expiry → `200 {}`; unknown/expired key → `404 PublicApi.ListenKeyNotFound` |
| `DELETE /api/v1/userDataStream?listenKey=…` | listen key itself | invalidates → `200 {}`; unknown → `404` |

**Honest scope note**: re-broadcasting user events (order updates, fills, balance changes) over a listen-key-authenticated stream is **deferred** — see section 10. Today, use the authenticated SignalR hub for user events (section 8); the lifecycle endpoints above are the stable surface a future `/hubs/v1/user` relay will consume.

VI> Vòng đời listen-key theo quy ước Binance: `POST` tạo key (gắn với user của API key, hiển thị một lần, hạn 24 giờ trượt, chỉ lưu SHA-256), `PUT` gia hạn, `DELETE` thu hồi. **Ghi chú trung thực**: việc phát lại sự kiện người dùng qua stream dùng listen-key còn **trì hoãn** (mục 10) — hiện dùng hub SignalR có xác thực ở mục 8; các endpoint vòng đời trên là bề mặt ổn định cho relay tương lai.

## 8. Streams (SignalR bridge)

Scoped decision (API-002): a raw WebSocket `/ws/v1/stream` with Binance's SUBSCRIBE frames is **not implemented in this pass**. The production stream API today is the JSON SignalR hub the exchange UI itself uses — documented here as the stream contract for bots.

### Market streams — hub `/hubs/exchange` (anonymous)

Client → server methods (JSON, default SignalR protocol):

- `Subscribe(pair)` — join the pair's group (e.g. `"BTCUSDT"`).
- `Unsubscribe(pair)` — leave it.

Server → client pushes (amounts are strings; `pair` names the symbol):

| Method | Payload | Cadence |
|---|---|---|
| `DepthUpdated` | `{ pair, lastSequence, bids: [[price,qty]…desc], asks: [[price,qty]…asc] }` — top-20 full snapshot; on a `lastSequence` gap > 1, refetch REST depth | on book change |
| `TradesUpdated` | `{ pair, trade: { id, price, quantity, side, timestamp } }` — `side` is the aggressor | immediate |
| `TickerUpdated` | `{ pair, stats: { lastPrice, changePercent, highPrice, lowPrice, volumeBase, volumeQuote, bestBid, bestAsk } }` | ~250 ms |

### User events — same hub, JWT-authenticated connections

`OrderUpdated { orderId, clientOrderId, pair, side, type, timeInForce, price, stopPrice, quantity, filledQuantity, avgFillPrice, status, reason, createdAt, updatedAt }`, `MyTradeExecuted { tradeId, pair, orderId, role, side, price, quantity, fee, feeAsset, timestamp }`, `BalancesChanged { balances: [{ assetCode, available, locked }] }`.

Authenticate with the access token as query string (`?access_token=…`) — the same session token the web app uses. Reconnection guidance: reconnect with backoff, re-subscribe groups, and resync depth via REST on `lastSequence` gaps. Heartbeats: SignalR keep-alives (ping) every ~15 s.

**Scoped out**: authenticating the hub with a listen key (see section 7).

VI> Quyết định phạm vi (API-002): WebSocket thô `/ws/v1/stream` theo giao thức SUBSCRIBE của Binance **chưa làm** trong đợt này. Stream API hiện tại là hub SignalR JSON mà chính UI sàn dùng: `/hubs/exchange` — `Subscribe(pair)/Unsubscribe(pair)`, nhận `DepthUpdated` (top-20 + lastSequence, có gap thì fetch lại REST), `TradesUpdated`, `TickerUpdated` (~250ms); sự kiện người dùng (`OrderUpdated`, `MyTradeExecuted`, `BalancesChanged`) đến với kết nối đã xác thực JWT (token qua query string). Kết nối lại với backoff, đăng ký lại group, đồng bộ lại depth qua REST.

## 9. Error codes

Failures are RFC 7807 problem details with a stable machine-readable `code` extension (we keep the problem-details envelope instead of Binance's `{code, msg}`; the mapping to Binance's numeric families is shown for porting):

| HTTP | `code` (ours) | Binance family | When |
|---|---|---|---|
| 400 | `Trading.PairNotFound` | −1121 | unknown symbol |
| 400 | `Trading.InvalidPriceTick` / `Trading.InvalidQuantityStep` | −4014 | filter violation |
| 400 | `Trading.BelowMinNotional` | −1013 | order value below minimum |
| 400 | `Trading.PriceBandExceeded` | −4012 | price outside the band around last trade |
| 400 | `Trading.InsufficientFunds` (+ `asset`/`required`/`available`) | −2010 | not enough balance to lock |
| 400 | `Trading.MarketOrderFields` | −1106 | market order with price/timeInForce |
| 400 | `Trading.DuplicateClientOrderId` | −4116 | clientOrderId reuse |
| 400 | `PublicApi.InvalidDepthLimit` / `InvalidInterval` / `InvalidLimit` / `InvalidSymbols` | −1120 / −1018 | bad query parameters |
| 401 | (auth handler, generic) | −2014/-2015 | bad/missing signature, stale timestamp, revoked key |
| 403 | (authorization) | — | valid key, missing required scope |
| 404 | `Trading.OrderNotFound` / `PublicApi.ListenKeyNotFound` | −2011 | unknown order / listen key |
| 429 | — | −1003 | rate limit (see section 3) |
| 418 | — | — | repeat offender, blocked 2 min |

VI> Lỗi trả về dạng RFC 7807 kèm phần mở rộng `code` ổn định (giữ problem-details thay vì `{code,msg}` của Binance; cột "Binance family" để đối chiếu khi chuyển hệ thống). Ví dụ: `Trading.PairNotFound` ~ −1121, `Trading.InsufficientFunds` ~ −2010 (kèm asset/required/available), 403 = key hợp lệ nhưng thiếu scope, 429/418 xem mục 3.

## 10. Roadmap / deferred

Honest list of what is intentionally out of this pass:

- **Raw WebSocket `/ws/v1/stream`** with Binance SUBSCRIBE/UNSUBSCRIBE frames (API-002 raw WS). The SignalR bridge (section 8) is the documented stream API meanwhile.
- **User-data re-broadcast over listen keys** (`/hubs/v1/user`): Trading publishes user events on its hub per user id; a listen-key → principal mapping needs an in-process event bridge that does not exist yet. The listen-key lifecycle (section 7) is stable and will not change shape.
- Kline trailing columns (quote volume, trade count, taker volumes) and non-sparse buckets once volume tracking demands them.
- `OTA`/order-amend and batch endpoints (`POST /api/v1/order/cancel` alias), exchangeInfo `GET /exchangeInfo?symbol=` filter.

VI> Danh sách trung thực những gì chưa làm trong đợt này: WebSocket thô `/ws/v1/stream` (API-002 raw WS) — tạm dùng cầu SignalR ở mục 8; phát lại user-data qua listen key (`/hubs/v1/user`) cần cầu sự kiện in-process chưa có (vòng đời listen-key đã ổn định, không đổi hình dạng); các cột kline phía sau (quote volume, số lệnh, khối lượng taker) và bucket liên tục; amend/batch endpoints.
