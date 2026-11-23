# Architecture Decision Records

We record significant technical decisions as lightweight ADRs (MADR-lite). An ADR is immutable once **Accepted**; to change a decision, write a new ADR that supersedes it.

| # | Title | Status |
|---|---|---|
| [0001](./0001-modular-monolith.md) | Modular monolith on ASP.NET Core 10 | Accepted |
| [0002](./0002-postgresql-timescaledb-redis.md) | PostgreSQL + TimescaleDB + Redis | Accepted |
| [0003](./0003-custom-cqrs-no-mediatr.md) | In-house CQRS abstractions instead of MediatR | Accepted |
| [0004](./0004-jwt-refresh-cookie-auth.md) | JWT access tokens + rotating refresh token cookie | Accepted |
| [0005](./0005-money-and-ledger.md) | Money representation and double-entry ledger | Accepted |
| [0006](./0006-matching-engine-design.md) | Matching engine design | Proposed |
| [0007](./0007-custody-strategy.md) | Custody strategy | Proposed |
| [0008](./0008-kyc-provider.md) | KYC provider integration behind an abstraction | Accepted (simulated shipped) |

## Writing a new ADR

1. Copy the template below to `NNNN-short-title.md` (next free number).
2. Open a PR labelled `type:adr`; discuss in the PR.
3. Merge when accepted and add it to the table above.

```markdown
# NNNN. Title

- **Status:** Proposed | Accepted | Superseded by NNNN | Deprecated
- **Date:** YYYY-MM-DD
- **Deciders:** names / roles

## Context
What forces are at play? What problem are we solving?

## Decision
What we decided, stated clearly.

## Consequences
Positive, negative and neutral outcomes. Follow-up work.

## Alternatives considered
Options rejected and why.
```
