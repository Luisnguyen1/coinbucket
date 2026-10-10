## Summary

<!-- What does this PR change and why? Keep it short; link to the issue for background. -->

Closes #

## Type of change

- [ ] ✨ Feature
- [ ] 🐛 Bug fix
- [ ] ♻️ Refactor (no behavior change)
- [ ] 🧪 Tests only
- [ ] 📝 Docs / ADR
- [ ] 🔧 Build / CI / tooling
- [ ] 🗃️ Database migration

## How was this tested?

<!-- Unit / integration tests added, manual steps, screenshots or recordings for UI changes. -->

## Checklist

- [ ] Title follows Conventional Commits (`feat(market): …`, `fix(identity): …`)
- [ ] Tests added/updated and `dotnet test` / `npm run test` pass locally
- [ ] Architecture tests pass (no cross-module references except via `Contracts`)
- [ ] Formatting and lint pass (`dotnet csharpier check backend`, `npm run lint`, `npm run format:check`)
- [ ] API changes are reflected in OpenAPI and the frontend types are regenerated
- [ ] EF Core migrations reviewed (generated SQL checked, backwards compatible, no data loss)
- [ ] No secrets, keys, tokens or real personal data committed
- [ ] Docs / ADR / `AGENTS.md` updated if conventions or architecture changed

## Security & money impact

- [ ] This PR touches authentication, authorization, balances, orders, withdrawals, KYC or audit logging.
      If checked, request a review from a security champion and describe the risk and mitigations below.

<!-- Risk notes: -->

## Screenshots (UI changes)

<!-- Before / after -->
