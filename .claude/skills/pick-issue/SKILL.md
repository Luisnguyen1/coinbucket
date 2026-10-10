---
name: pick-issue
description: Work a CoinBucket GitHub issue end-to-end — read the issue and its acceptance criteria, create a correctly named branch, plan, implement with tests, self-review, and open a PR linked to the issue. Use when the user says "work on issue #N", "pick up MKT-012", or "take the next issue".
---

# Work an issue from the board

## 1. Understand
- Fetch the issue: `gh issue view <N> --comments` (or the GitHub MCP). Feature IDs like `MKT-012` appear in the title as `[MKT-012]`. Find them with `gh issue list --search "MKT-012 in:title"`.
- Read the description, **acceptance criteria**, dependencies and linked epic. Check `docs/backlog/features.md` for context.
- If a dependency isn't done or the criteria are ambiguous, stop and ask the user before coding.

## 2. Branch
```bash
git switch main && git pull
git switch -c feat/<N>-<short-kebab-title>      # fix/, refactor/, chore/, docs/ as appropriate
```

## 3. Plan
List the files to touch, mapped to acceptance criteria. Use the matching skill: `new-endpoint`, `new-module`, `ef-migration` or `new-frontend-feature`. For large issues, propose splitting before starting.

## 4. Implement + test
- Small commits with Conventional Commits, e.g. `feat(market): add categories endpoint`.
- Every acceptance criterion gets a test. Run the checks from AGENTS.md.

## 5. Self-review
- Run the `code-reviewer` subagent on the diff. For auth, money, wallet, KYC or user-data changes, also run `security-reviewer`.
- Fix the findings. Check that CI-equivalent commands pass locally.

## 6. Pull request (ask the user before pushing)
```bash
git push -u origin HEAD
gh pr create --fill --body-file - <<'EOF'
## Summary
<what & why>

Closes #<N>

## Acceptance criteria
- [x] ...

## Test plan
- ...
EOF
```
Use the PR template sections (`.github/pull_request_template.md`). The PR title follows Conventional Commits.
