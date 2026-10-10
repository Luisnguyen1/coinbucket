# Product Backlog

This folder holds the CoinBucket product backlog, so that roadmap changes are reviewed in pull requests like code. It is the source for the GitHub Project.

| File | Purpose |
|---|---|
| [`features.md`](./features.md) | Readable catalog: phases → epics → features, with acceptance criteria |
| [`backlog.json`](./backlog.json) | Machine-readable copy used by [`scripts/github/sync-backlog.mjs`](../../scripts/github/sync-backlog.mjs) |

> Keep both files consistent. When you add or change a feature, update `backlog.json` and `features.md` in the same PR.

## Structure

```
Phase (P1…P5)            → GitHub milestone + label phase:Px
└── Epic (EPIC-XXX)      → issue labelled type:epic + epic:<key>
    └── Feature (XXX-NNN)→ issue labelled type:feature, linked as a sub-issue of its epic
```

| Phase | Theme | Exit criteria |
|---|---|---|
| **P1** | MVP — Market Data & Listings | Public market site with live prices, charts, discovery, watchlist and basic accounts, deployed to staging |
| **P2** | Accounts Security & KYC | 2FA, sessions, KYC tiers and limits, audit log, notifications, admin foundation |
| **P3** | Spot Exchange | Ledger, matching engine, trading UI and public API working on internal (testnet-funded) balances |
| **P4** | Wallets, Real Money & Compliance | Custody, deposits and withdrawals, reconciliation, AML, production hardening → **go-live** |
| **P5** | Growth & New Products | Alerts, portfolio, i18n, mobile, convert, earn, P2P, derivatives |

Feature IDs use the epic prefix plus a number (`MKT-003`). **IDs never change or get reused.** If a feature is dropped, set it to `"status": "dropped"` instead of deleting it.

## Fields

| Field | Values | Meaning |
|---|---|---|
| **Size** | `XS` < ½ day · `S` 1–2 days · `M` 3–5 days · `L` 1–2 weeks · `XL` > 2 weeks | Rough effort for one developer. **Split XL items before starting them.** |
| **Priority** | `P0` must-have · `P1` should-have · `P2` could-have · `P3` later | Priority *within the item's phase* (MoSCoW-style) |
| **Area** | Backend · Frontend · Full-stack · DevOps · Security · Docs | Which skills the item needs |
| **Status** | `done` · `todo` (`dropped` if removed) | `done` marks what the base repository already implements |
| **dependsOn** | feature IDs | Must be done, or at least have stable contracts, before this item starts |

## Labels created by the sync script

- `type:epic`, `type:feature`
- `phase:P1` … `phase:P5`
- `epic:<key>` (e.g. `epic:mkt`)
- `size:XS` … `size:XL`
- `priority:P0` … `priority:P3`
- `area:backend`, `area:frontend`, `area:fullstack`, `area:devops`, `area:security`, `area:docs`

Plus the manual labels used by issue templates: `type:bug`, `needs-triage`, `security`.

## Syncing to GitHub

```bash
# 1. Preview. Dry run is the default; it creates nothing.
node scripts/github/sync-backlog.mjs --repo <owner>/coinbucket

# 2. Create labels, milestones, epics and features (P1 only, to start)
node scripts/github/sync-backlog.mjs --repo <owner>/coinbucket --phase P1 --apply

# 3. Also add them to a Project v2 and set its fields
gh auth refresh -s project
node scripts/github/sync-backlog.mjs --repo <owner>/coinbucket --apply --project <number> --owner <owner>
```

The script is idempotent: issues are matched by their `[ID]` title prefix, so running it again only creates what is missing. See [`scripts/github/README.md`](../../scripts/github/README.md) and [`create-project.md`](../../scripts/github/create-project.md).

## Workflow

1. **Refinement.** Each week, the team reviews the next P0/P1 items, splits anything L or larger, and makes the acceptance criteria concrete.
2. **Planning.** Pull items into the current iteration on the Project board, respecting `dependsOn`.
3. **Delivery.** Branch `feat/<issue-number>-short-name` and open a PR with `Closes #<issue>`. See [contributing.md](../contributing.md).
4. **Changing scope.** Edit `backlog.json` and `features.md` in a PR, then re-run the sync script.
