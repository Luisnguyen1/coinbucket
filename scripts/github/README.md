# GitHub automation scripts

## `create-project-tasks.mjs` (đang dùng)

Tạo GitHub Project **"CoinBucket — Lộ trình phát triển"** từ [`docs/backlog/tasks.vi.json`](../../docs/backlog/tasks.vi.json): task kỹ thuật chi tiết bằng tiếng Việt cho P1–P3, epic cho P4–P5, người phụ trách placeholder (Thành viên 1–5).

- Labels (`type:`, `phase:`, `priority:`, `size:`, `area:`, `epic:`, `Thành viên N`), một milestone cho mỗi giai đoạn
- Epic issues; task issues là **sub-issue** của epic, có liên kết **blocked by** theo phụ thuộc
- Project v2 với các trường: Status (Backlog / Sẵn sàng / Đang làm / Đang review / Hoàn thành), Loại, Giai đoạn, Ưu tiên, Kích thước, Mảng, Người phụ trách, Epic, Ước lượng (ngày)
- Idempotent: issues are matched by their `[ID]` title prefix, so a re-run after a failure only creates what is missing

```bash
gh auth refresh -h github.com -s project                                   # once
node scripts/github/create-project-tasks.mjs --repo Luisnguyen1/coinbucket          # dry run: plan + workload per member
node scripts/github/create-project-tasks.mjs --repo Luisnguyen1/coinbucket --apply  # create
```

### Views (create manually — GitHub has no API for views)
1. **Board** — layout Board, group by *Status*, filter `Loại:Task`.
2. **Theo người** — layout Table, group by *Người phụ trách*, sort by *Ưu tiên*, show *Ước lượng (ngày)* sum.
3. **Theo epic** — layout Table, group by *Epic*.
4. **Roadmap** — layout Roadmap, group by *Giai đoạn* (add an *Iteration* field "Sprint" first if you plan by sprint).

When real people join: assign them on the issues (or bulk-edit in the Table view) and keep or delete the *Người phụ trách* field and `Thành viên N` labels.

## `sync-backlog.mjs` (feature-level, English — alternative)

> Don't run both scripts against the same repo: they share the `[EPIC-…]` title prefixes.

Pushes [`docs/backlog/backlog.json`](../../docs/backlog/backlog.json) to GitHub. It:

1. Creates or updates **labels** (phase, epic, size, priority, area, type).
2. Creates one **milestone** per phase.
3. Creates one **issue per epic** and **one per feature**. Feature issues include the description, an acceptance-criteria checklist, dependencies and a Definition of Done. Epic issues list their features as a task list.
4. Links each feature as a **sub-issue** of its epic.
5. Closes features already implemented in the base repo (`status: done`) as *completed*, so the board starts with an accurate history. Pass `--skip-done` to leave them out entirely.
6. Optionally adds every issue to a **GitHub Project (v2)** and sets the `Phase`, `Priority`, `Size`, `Epic` and `Status` fields if they exist.

It is **idempotent**: issues are matched by their `[ID]` title prefix (e.g. `[MKT-003]`) and never duplicated. Re-run it after you change the backlog.

### Prerequisites

- Node.js 18+ (no npm packages needed)
- [GitHub CLI](https://cli.github.com/), signed in: `gh auth login`
- To use Projects, the token needs the `project` scope:
  ```bash
  gh auth refresh -s project
  ```
- The target repository must already exist and you need write access to it.

### Usage

```bash
# Dry run (default): prints every gh command it would run, changes nothing
node scripts/github/sync-backlog.mjs --repo <owner>/coinbucket

# Create the Phase 1 issues only
node scripts/github/sync-backlog.mjs --repo <owner>/coinbucket --phase P1 --apply

# Everything, added to project number 1 owned by <owner>
node scripts/github/sync-backlog.mjs --repo <owner>/coinbucket --apply --project 1 --owner <owner>
```

| Flag | Description |
|---|---|
| `--repo owner/name` | Target repository (**required**) |
| `--apply` | Actually perform changes (without it: dry run) |
| `--phase P1[,P2]` | Restrict to one or more phases |
| `--project <n>` / `--owner <login>` | Add to Project v2 `n` owned by `login` (owner defaults to the repo owner) |
| `--skip-done` | Do not create issues for features already done in the base repo |
| `--no-sub-issues` | Skip linking features as sub-issues of their epic |
| `--delay <ms>` | Pause between write calls (default 800 ms) to stay under GitHub's secondary rate limits |
| `--file <path>` | Use a different backlog JSON |

Creating the full backlog (~150 issues) takes a few minutes because of the rate-limit delay.

### Notes

- The dry run tries to read the repo's existing issues. If the repo does not exist yet, or `gh` is offline, it warns and assumes there are none.
- Project field matching is case-insensitive. For a single-select field, an option matches if its name equals the value or starts with it, so a `Phase` option called `P1 — MVP` matches `P1`. Text fields get the raw value.
- The script never deletes or edits feature issues once they exist, so your manual changes on GitHub are safe. The only edit it makes is rewriting an epic's task list right after it creates new features under that epic.

## `create-project.md`

The recommended GitHub Project (v2) setup. See [create-project.md](./create-project.md).
