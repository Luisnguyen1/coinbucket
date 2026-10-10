# Setting up the CoinBucket GitHub Project (v2)

Follow these steps once, after the repository exists on GitHub.

## 1. Create the project

```bash
gh auth refresh -s project                      # Projects need this scope
gh project create --owner <owner> --title "CoinBucket Roadmap"
gh project list --owner <owner>                 # note the project NUMBER
gh project link <number> --owner <owner> --repo <owner>/coinbucket
```

## 2. Add custom fields

`Status` exists by default. Rename its options to **Backlog, Todo, In Progress, In Review, Done**. The sync script sets `Todo` and `Done`.

```bash
P=<number>; O=<owner>
gh project field-create $P --owner $O --name "Phase"    --data-type SINGLE_SELECT --single-select-options "P1 — MVP Market Data,P2 — Security & KYC,P3 — Spot Exchange,P4 — Wallets & Compliance,P5 — Growth"
gh project field-create $P --owner $O --name "Priority" --data-type SINGLE_SELECT --single-select-options "P0,P1,P2,P3"
gh project field-create $P --owner $O --name "Size"     --data-type SINGLE_SELECT --single-select-options "XS,S,M,L,XL"
gh project field-create $P --owner $O --name "Epic"     --data-type TEXT
```

Add these in the web UI (the CLI cannot create them):

- **Iteration**: 2-week iterations, starting on your sprint start day.
- **Start date** and **Target date** (Date fields), if you want a dated roadmap.

> The `Phase` options start with `P1`…`P5`, so the sync script can match them by prefix.

## 3. Create views

| View | Layout | Configuration |
|---|---|---|
| **Board** | Board | Group by `Status`. Filter `-label:type:epic` so only features show. Show `Priority`, `Size`, assignees |
| **Current iteration** | Board | Filter `iteration:@current`. Group by `Status` |
| **Roadmap** | Roadmap | Group by `Phase`. Dates from `Iteration` (or Start/Target date). Filter `label:type:epic` for a high-level view |
| **By epic** | Table | Group by `Epic`. Sort by `Priority`. Show `Phase`, `Size`, `Status`, sub-issue progress |
| **Backlog** | Table | Filter `status:Backlog,Todo no:iteration`. Sort by `Phase`, then `Priority` |
| **My work** | Table | Filter `assignee:@me -status:Done` |

## 4. Turn on automations

In Project → ⋯ → **Workflows**:

- *Item added to project* → Status `Todo`
- *Item reopened* → Status `Todo`
- *Pull request merged* / *Item closed* → Status `Done`
- *Auto-add to project*: filter `is:issue,pr label:type:feature,type:bug` for `<owner>/coinbucket`

## 5. Populate it from the backlog

```bash
node scripts/github/sync-backlog.mjs --repo <owner>/coinbucket                                   # preview
node scripts/github/sync-backlog.mjs --repo <owner>/coinbucket --apply --project <number> --owner <owner>
```

## 6. Team conventions

- One assignee per feature issue. Pair with co-assignees if needed.
- Move a card to **In Progress** when you open the branch, and to **In Review** when the PR is ready.
- Split an `L` or `XL` item into sub-issues before you start it.
- Bugs use the *Bug report* issue template and get `Priority` set during triage.
