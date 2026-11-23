# API Keys — HMAC Request Signing / Ký yêu cầu bằng HMAC

SEC-005 · Account Security. Users create API keys in the security settings (`POST /api/auth/api-keys`) and use them to authenticate requests to CoinBucket's public API (market + trading, API-001) with an HMAC-SHA256 signature.

SEC-005 · Bảo mật tài khoản. Người dùng tạo API key trong phần cài đặt bảo mật (`POST /api/auth/api-keys`) và dùng để xác thực các yêu cầu tới API công khai của CoinBucket (thị trường + giao dịch, API-001) bằng chữ ký HMAC-SHA256.

## 1. Creating a key / Tạo key

```http
POST /api/auth/api-keys          (bearer session required / cần phiên đăng nhập)
{
  "label": "Market bot",
  "scopes": ["read", "trade"],
  "ipWhitelist": ["203.0.113.5"],
  "requires2Fa": false
}
```

- `scopes`: subset of `read`, `trade`, `withdraw`.
- `withdraw` **requires** a non-empty `ipWhitelist`.
- `requires2Fa: true` requires the account to have TOTP 2FA enabled; the key then only works while 2FA stays enabled.

Response `201` (secret shown **once** — store it now / mật khẩu hiện **một lần duy nhất** — hãy lưu ngay):

```json
{
  "id": "0193…",
  "keyId": "cbk_Ax8f-…",        // public, sent in X-API-KEY
  "secret": "cbk_secret_…",     // 64+ chars, HMAC key. Never shown again.
  "label": "Market bot",
  "scopes": ["read", "trade"],
  "ipWhitelist": ["203.0.113.5"],
  "requires2Fa": false,
  "createdAt": "2026-11-11T00:00:00Z"
}
```

Other endpoints / Các endpoint khác: `GET /api/auth/api-keys` (list, no secrets), `DELETE /api/auth/api-keys/{id}` (revoke — immediate).

## 2. Signing a request / Ký yêu cầu

Send three headers / Gửi ba header:

| Header | Value |
|---|---|
| `X-API-KEY` | the public key id (`cbk_…`) |
| `X-TIMESTAMP` | milliseconds since Unix epoch |
| `X-SIGNATURE` | lowercase hex HMAC-SHA256 of the canonical string |

### Canonical string / Chuỗi chuẩn

```text
{timestamp} + "\n" + {METHOD} + "\n" + {pathAndQuery} + "\n" + {sha256Hex(body)}
```

- `timestamp` — the exact same value as the `X-TIMESTAMP` header (milliseconds, e.g. `1762867200123`).
- `METHOD` — HTTP method, uppercase (`GET`, `POST`, `DELETE`).
- `pathAndQuery` — path plus query string, exactly as sent: `/api/market/coins?page=1`.
- `sha256Hex(body)` — lowercase hex SHA-256 of the raw request body; for an empty body this is SHA-256 of `""` = `e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855`.

Signature / Chữ ký:

```text
X-SIGNATURE = lowercase_hex( HMAC-SHA256( secretUTF8, canonicalStringUTF8 ) )
```

### Example / Ví dụ

```js
const timestamp = Date.now().toString();
const body = ""; // GET
const canonical = [
  timestamp,
  "GET",
  "/api/market/coins?page=1",
  sha256Hex(Uint8Array.from([])), // hash of empty body
].join("\n");
const signature = hmacSha256(secret, canonical); // → hex, lowercase
// headers: X-API-KEY, X-TIMESTAMP: timestamp, X-SIGNATURE: signature
```

## 3. Validation rules / Quy tắc xác thực

- **recvWindow**: `|serverNow − X-TIMESTAMP| ≤ 5000 ms` (default). Configurable server-side via `Identity:ApiKeys:RecvWindowMilliseconds`. Outside the window → `401`. / Ngoài cửa sổ thời gian → `401`.
- Signature compared in constant time. Mismatch → `401`.
- Non-empty `ipWhitelist`: request source IP must match exactly (IPv4/IPv6; IPv4-mapped IPv6 normalized). Otherwise → `401`.
- Revoked or unknown key → `401`.

## 4. Scopes & authorization policies / Phạm vi & chính sách

On success the principal carries claim `sub` (user id), `keyId` and one `scope` claim per granted scope. Policies registered by the Identity module (names stable, reuse in the public API wave):

| Scope request value | `scope` claim / policy name | Meaning / Ý nghĩa |
|---|---|---|
| `read` | `api_read` | read market + account data |
| `trade` | `api_trade` | place/cancel orders |
| `withdraw` | `api_withdraw` | withdrawals (requires IP whitelist) |

Also / Ngoài ra: scheme `"ApiKey"` (`ApiKeyAuthDefaults.Scheme` in `CoinBucket.Modules.Identity.Contracts`), policy `"ApiKey"` = any valid key; scope policies named exactly `api_read`, `api_trade`, `api_withdraw` (`ApiKeyScopes`). Protect an endpoint with `.RequireAuthorization("api_trade")` etc.

## 5. Security notes / Lưu ý bảo mật

- The secret is stored encrypted (AES-GCM, ASP.NET Data Protection); a database dump alone cannot recover it. / Secret được mã hóa khi lưu; chỉ trích CSDL không đủ để khôi phục.
- Never send the secret in a request, URL, or log it. / Không bao giờ gửi secret trong yêu cầu, URL hoặc ghi vào log.
- If a secret may have leaked, revoke the key immediately (`DELETE /api/auth/api-keys/{id}`). / Nếu nghi lộ secret, thu hồi key ngay lập tức.
