# 0005. Money representation and double-entry ledger

- **Status:** Accepted
- **Date:** 2026-10-10

## Context

Crypto assets have up to 18 decimal places (ETH wei) and values range from fractions of a cent to billions. Floating point causes rounding errors; mutable balance columns make it impossible to explain how a balance came to be. Regulators and auditors require full traceability and reconciliation.

## Decision

### Representation

- C#: `decimal`. A `Money`/`Quantity` value object pairs an amount with an asset code and enforces the asset's precision.
- Postgres: `numeric(38,18)` for amounts and prices.
- Each asset defines its precision; each trading pair defines tick size (price) and lot size (quantity). Rounding is explicit: **round down** amounts credited to users, **round up** fees — never silently.
- **APIs:** trading, wallet and ledger APIs serialize amounts as **strings** (e.g. `"0.00012345"`) to avoid JavaScript number precision loss. The frontend uses a decimal library (`decimal.js` / `big.js`) for arithmetic. Market data display endpoints (P1) may use JSON numbers because they are informational only.

### Double-entry ledger (Wallet module, P3)

- Accounts per `(owner, asset, purpose)` — e.g. `user:123:BTC:available`, `user:123:BTC:locked`, `exchange:fees:BTC`, `custody:hot:BTC`.
- Every business operation (deposit, order lock, trade settlement, fee, withdrawal) writes one **journal entry** with ≥ 2 postings whose sum per asset is **zero**.
- Postings are **immutable**; corrections are reversing entries. Each entry carries a unique business reference (idempotency) and an audit actor.
- A balance table (available/locked) is updated in the same transaction for fast reads, guarded by `CHECK (amount >= 0)`, and verified against postings by a scheduled integrity job.

### Idempotency

Every money-moving command accepts an idempotency key / client id; duplicate requests return the original result.

## Consequences

- ✅ Exact arithmetic, full audit trail, straightforward reconciliation and proof of reserves.
- ⚠️ More rows and more design effort than a simple `balance` column; settlement must be carefully batched for trading throughput.
- ⚠️ `decimal` has ~28–29 significant digits; values near the limits of `numeric(38,18)` cannot round-trip. Boundary conversions must be covered by property-based tests and asset limits configured accordingly.

## Alternatives considered

- **Integer minor units (`long` satoshis/wei)** — exact and fast, but wei amounts overflow `long`; would require `BigInteger` everywhere. May be used inside the matching engine (scaled integers per pair).
- **Single balance column with history table** — simpler but history can drift from balance; rejected for a custodial exchange.
