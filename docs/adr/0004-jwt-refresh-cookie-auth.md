# 0004. JWT access tokens + rotating refresh token cookie

- **Status:** Accepted
- **Date:** 2026-10-10

## Context

The SPA and (later) the public API need stateless, horizontally scalable authentication. An exchange is a high-value target: token theft must have a small blast radius, sessions must be revocable, and the design must support 2FA, device management and step-up authentication later.

## Decision

- **ASP.NET Core Identity** manages users, password hashing, lockout, email confirmation tokens and (P2) TOTP authenticators.
- **Access token:** signed JWT, 15-minute lifetime, kept **in memory** by the SPA (not in localStorage), sent as `Authorization: Bearer`.
- **Refresh token:** random 256-bit value, stored **hashed** in the Identity schema with a family id, delivered as an `httpOnly`, `Secure`, `SameSite=Strict` cookie scoped to `/api/auth`. Every refresh **rotates** the token; presenting an already-used token revokes the whole family (reuse detection).
- The SPA reaches the API on the same origin (Vite proxy in dev, ingress in deployed environments), so cookies need no cross-site configuration.
- Public API clients (P3) authenticate with **API keys + HMAC signatures**, not JWTs.
- Signing keys come from configuration/secret store; key rotation via `kid` is a P2 hardening item.

## Consequences

- ✅ Short-lived bearer tokens limit damage from leaks; the refresh cookie is not readable by JavaScript.
- ✅ Sessions are revocable (logout, logout-everywhere, password reset revokes all families).
- ⚠️ Access tokens cannot be revoked before expiry; sensitive operations (withdrawals, API key creation) require server-side step-up checks (2FA).
- ⚠️ CSRF: `SameSite=Strict`, path scoping and POST-only refresh mitigate it; add an anti-CSRF header check if cross-site usage is ever introduced.

## Alternatives considered

- **Identity bearer tokens (`MapIdentityApi`)** — proprietary token format, less control over rotation/reuse detection.
- **External IdP (Keycloak, Auth0, Entra External ID)** — strong option for later; more infrastructure/cost now. Token issuance is isolated in the Identity module so we can migrate.
- **Server-side cookie sessions only** — simplest for the SPA but does not serve the public API.
