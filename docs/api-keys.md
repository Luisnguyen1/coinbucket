# API Keys / Khóa API (SEC-005)

SEC-005 account security: HMAC-signed API keys for `/api/v1/**` trading/market API. Manage keys at `/api/account/api-keys` (JWT session + email verified). Use keys only on `/api/v1/**`.

## Manage keys (JWT) / Quản lý key (JWT)

All endpoints require `Authorization: Bearer <access token>` and verified email.

```http
GET    /api/account/api-keys
POST   /api/account/api-keys
PATCH  /api/account/api-keys/{id}
DELETE /api/account/api-keys/{id}
```

### Create

```json
POST /api/account/api-keys
{
  "label": "Market bot",
  "scopes": ["read", "trade"],
  "ipWhitelist": ["203.0.113.5"],
  "twoFactorCode": "123456"
}
```

Rules:
- 2FA must be enabled; create/update require TOTP code.
- Scopes: `read`, `trade`, `withdraw`. `read` always granted.
- `withdraw` requires non-empty `ipWhitelist`.
- No whitelist => key expires in 90 days. Max 20 active keys/user.
- Response `201` returns `secret` once; store it now. Later GET/PATCH never return secret.

```json
{
  "id": "...",
  "apiKey": "cbk_<32 base62>",
  "secret": "<base64url 32 bytes, shown once>",
  "label": "Market bot",
  "scopes": ["read", "trade"],
  "ipWhitelist": ["203.0.113.5"],
  "createdAt": "...",
  "expiresAt": null
}
```

## HMAC signing / Ký HMAC (SEC-005-BE2)

Send headers:

| Header | Value |
|---|---|
| `X-CB-APIKEY` | `cbk_...` key id |
| `X-CB-TIMESTAMP` | milliseconds since Unix epoch |
| `X-CB-RECV-WINDOW` | optional, default 5000, max 60000 |
| `X-CB-SIGNATURE` | lowercase hex HMAC-SHA256(secret, canonical) |

Canonical string:

```text
timestamp + METHOD + pathAndQuery + rawBody
```

- `METHOD` uppercase (`GET`, `POST`, `DELETE`).
- `pathAndQuery` exact path and query, e.g. `/api/v1/account?recvWindow=5000`.
- `rawBody` exact request body bytes as UTF-8 text; empty for no body.

Validation:
- `|serverNow - timestamp| <= recvWindow`, and timestamp not more than 1s in future.
- Constant-time signature compare. Missing/invalid headers/signature/timestamp => 401.
- Revoked/expired/unknown key => 401 `Identity.InvalidApiKey`.
- IP not in whitelist => 401 `Identity.ApiKeyIpNotAllowed`.
- Replay signature in recv window => 401 `Identity.ApiKeyReplay`.

## Policies / Chính sách

| Policy | Scheme | Requirement |
|---|---|---|
| `ApiKeyRead` | ApiKey | `cb_scope=read` |
| `ApiKeyTrade` | ApiKey | `cb_scope=trade` |
| `ApiKeyWithdraw` | ApiKey | `cb_scope=withdraw` |
| `UserOrApiKeyRead` | JWT or ApiKey | authenticated user, or ApiKey with read |

Check key with:

```http
GET /api/v1/account/api-key
X-CB-APIKEY / X-CB-TIMESTAMP / X-CB-RECV-WINDOW / X-CB-SIGNATURE
```

Returns `{ "apiKey": "cbk_...", "scopes": ["read"], "ipWhitelistEnabled": true }`.

## Security notes

- Secret stored as DataProtection ciphertext; DB dump cannot recover plaintext.
- Never send secret in URL, query, logs, or bodies except create response.
- Revoke leaked key immediately: `DELETE /api/account/api-keys/{id}`.
