# Security

CoinBucket will hold customer funds. Attackers target exchanges first, and mistakes are often irreversible. This document is the security baseline for everyone who writes code, reviews code or operates the platform.

## Reporting a vulnerability

**Do not open a public issue.** Report it privately via **GitHub → Security → Report a vulnerability** (Security Advisories), or contact the tech lead directly. Include reproduction steps and impact. We acknowledge reports within 2 working days.

## Security baseline

### Identity & access

- Passwords hashed by ASP.NET Core Identity (PBKDF2, default iteration count or higher). A modern password policy is enforced; breached-password check comes in P2 (`SEC-006`).
- Access tokens are short-lived (15 min) JWTs held in memory by the SPA. Refresh tokens rotate, are stored hashed, travel only in an `httpOnly; Secure; SameSite=Strict` cookie, and token reuse revokes the token family ([ADR-0004](./adr/0004-jwt-refresh-cookie-auth.md)).
- Rate limiting and account lockout on all authentication endpoints. Error messages are generic and never reveal whether an account exists.
- 2FA (TOTP) arrives in P2 and becomes **mandatory** for withdrawals, API key management, security setting changes and **all staff accounts**.
- Staff use RBAC with least privilege. Sensitive admin actions need maker-checker (dual approval).
- API keys (P3) are scoped (read / trade / withdraw), HMAC-signed, optionally IP-whitelisted, and the secret is shown once and stored encrypted.

#### API keys (HMAC)

- Management endpoints: `GET/POST/PATCH/DELETE /api/account/api-keys` require a verified email JWT session. The plaintext secret is returned only by create.
- Authenticated request headers: `X-CB-APIKEY`, `X-CB-TIMESTAMP` (Unix ms), optional `X-CB-RECV-WINDOW` (ms, default 5000, max 60000), `X-CB-SIGNATURE` (lowercase hex).
- Canonical string: `{timestamp}{METHOD}{pathAndQuery}{body}`. `METHOD` is uppercase; `pathAndQuery` includes the request path and raw query string; `body` is the raw request body (empty string when absent).
- Signature: `hex(hmac_sha256(secret, canonical_string))`.
- Verification rejects missing/invalid/revoked/expired keys, IPs outside whitelist, timestamp outside recv window, replayed signatures in window, and invalid signatures. Failures return RFC 7807 ProblemDetails with stable `code`.
- Verification endpoint: `GET /api/v1/account/api-key` with API key auth returns `{ apiKey, scopes, ipWhitelistEnabled }`.

```bash
TS=$(date +%s%3N)
BODY=''
PATH_Q='/api/v1/account/api-key'
CANONICAL="${TS}GET${PATH_Q}${BODY}"
SIG=$(printf '%s' "$CANONICAL" | openssl dgst -sha256 -hmac "$SECRET" -hex | sed 's/^.* //')
curl -sS "https://localhost:5080${PATH_Q}" \
  -H "X-CB-APIKEY: $KEY_ID" \
  -H "X-CB-TIMESTAMP: $TS" \
  -H "X-CB-RECV-WINDOW: 5000" \
  -H "X-CB-SIGNATURE: $SIG"
```

### Money & data integrity

- `decimal` / `numeric(38,18)` only. `float` and `double` are never used for money ([ADR-0005](./adr/0005-money-and-ledger.md)).
- Balances change only through balanced, immutable double-entry ledger entries, inside a DB transaction.
- Every money-moving operation is **idempotent** (idempotency key, client order id, or tx hash + index).
- Concurrency is controlled with DB constraints, optimistic concurrency tokens or row locks. Never check-then-act without a guard.
- Scheduled reconciliation (ledger vs. balances vs. custody) raises a critical alert on any drift.

### Audit & monitoring

- Security, admin and financial actions write to an append-only, tamper-evident audit log (P2, `AUD-001`): actor, action, subject, before/after values, IP, user agent, trace id.
- Logs never contain passwords, tokens, API secrets, full card or ID numbers, or private keys. Emails and IPs are masked where possible.
- Alerts fire on authentication anomalies, ingestion failures, ledger drift and hot-wallet thresholds.

### Secrets & keys

- No secrets in the repo, ever. Locally use `dotnet user-secrets`; deployed environments use a secret manager or KMS. CI uses GitHub encrypted secrets with environment protection.
- JWT signing keys are rotated with a `kid`. Private keys and seed phrases live only in HSM or MPC custody and are never in the application DB, logs or environment variables ([ADR-0007](./adr/0007-custody-strategy.md)).
- If a secret is committed by accident: **rotate it immediately**. Removing it from git history is not enough.

### Infrastructure

- TLS everywhere, HSTS, and secure headers (CSP, X-Content-Type-Options, frame-ancestors).
- Databases and Redis on private networks only, with per-module DB roles (planned). Custody runs in an isolated network zone.
- WAF and DDoS protection in front of public endpoints. Containers run as non-root with minimal base images.
- Dependency updates via Dependabot, code scanning via CodeQL, and secret scanning plus push protection turned on in the repo.
- Backups are encrypted, restores are tested regularly, and the DR plan is documented (`OPS-002`).

### Compliance (P2–P4)

KYC tiers and limits, AML transaction monitoring, sanctions/PEP screening, travel rule, geo-blocking and data protection (GDPR / Vietnam PDPD). See phases P2 and P4 in the [feature catalog](./backlog/features.md). Get legal review before launching any new product or jurisdiction.

## Secure coding checklist (for every PR)

**Input & output**
- [ ] All external input is validated (FluentValidation for shape, domain invariants for rules); unknown fields are rejected or ignored safely
- [ ] No string-concatenated SQL. Use EF Core or parameterized `FormattableString` / `SqlQuery`
- [ ] Output is encoded by default. No `dangerouslySetInnerHTML` without sanitization
- [ ] Errors return `ProblemDetails` without stack traces or internal details (except in Development)

**AuthN / AuthZ**
- [ ] Every endpoint has an explicit authorization decision (`RequireAuthorization(...)` or a deliberate `AllowAnonymous`)
- [ ] Resource ownership is checked server-side, using the user id from claims and never from the request body (no IDOR)
- [ ] Sensitive operations require recent authentication or 2FA (step-up)
- [ ] Rate limits are applied to expensive or abusable endpoints

**Money & state**
- [ ] Amounts use `decimal` with explicit rounding; trading and wallet APIs carry amounts as strings
- [ ] The operation is idempotent and safe under concurrent duplicate requests
- [ ] Ledger entries balance; there are no direct balance updates
- [ ] The state change and its outbox/integration event commit atomically

**Data protection**
- [ ] No secrets, tokens or PII in logs, exceptions, URLs or analytics
- [ ] New personal data fields are documented (purpose, retention) and protected by authorization
- [ ] Cookies are `httpOnly`, `Secure` and `SameSite` where applicable

**Dependencies & config**
- [ ] New packages are maintained, license-compatible (no surprise commercial licenses) and pinned via central package management or the lockfile
- [ ] Security-relevant config has safe defaults (deny by default, HTTPS, strict CORS)

**Audit & observability**
- [ ] Security- and money-relevant actions are audited
- [ ] New external calls and background jobs have timeouts, retries with backoff, logs and traces

**Tests**
- [ ] Negative tests: unauthorized, forbidden, invalid input, duplicate request and concurrency
- [ ] Architecture tests still pass; boundaries were not weakened to make a change compile
