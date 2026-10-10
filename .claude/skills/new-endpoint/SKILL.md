---
name: new-endpoint
description: Add a backend use case end-to-end in CoinBucket — command or query record, FluentValidation validator, handler returning Result, Minimal API endpoint, and unit + integration tests. Use when asked to add/change an API endpoint, feature, or use case in an existing module.
---

# Add a use case + endpoint

Follow the module conventions in `AGENTS.md`. Reference implementations to copy from:
- Query with caching and paging: `backend/src/Modules/Market/CoinBucket.Modules.Market.Application/Coins/GetCoins.cs`
- Command with auth + idempotency: `backend/src/Modules/Market/CoinBucket.Modules.Market.Application/Watchlists/Watchlist.cs`
- Endpoints: `backend/src/Modules/Market/CoinBucket.Modules.Market.Infrastructure/Endpoints/`
- Integration tests: `backend/tests/CoinBucket.IntegrationTests/`

## Steps

1. **Clarify the contract first.** Write down: route (`api/<module>/...`), verb, request, response DTO, auth requirement, error cases (with stable codes like `<Module>.<Reason>`). If the issue has acceptance criteria, map each one to a test.
2. **Domain** (only if behavior or invariants change): add or extend the entity, keep invariants inside methods, and add new errors to `<Module>Errors`.
3. **Application**: create one file `Application/<Area>/<UseCase>.cs` containing:
   - `public sealed record <UseCase>Command|Query(...) : ICommand | ICommand<T> | IQuery<T>`. Put the user id **in the record**; the endpoint fills it from `IUserContext`.
   - `internal sealed class <UseCase>Validator : AbstractValidator<...>` for input rules (lengths, ranges, enums).
   - `internal sealed class <UseCase>Handler(...) : I...Handler<...>` that returns `Result`. Use `AsNoTracking()` + a DTO projection for reads, and inject `TimeProvider` for time.
   - If a read is hot, cache it with `HybridCache` and tag it so writes or syncs can invalidate it.
4. **Endpoint**: add an `internal sealed class <UseCase>Endpoint : IEndpoint` in `Infrastructure/Endpoints/`. Inject the handler interface and call `result.Match(...)`. Always set `.WithName()`, `.WithTags()` and `.Produces<T>()` / `.ProducesProblem(...)` / `.ProducesValidationProblem()`. Request/response record names must be **unique across the whole API** (e.g. `LoginRequest`, not a nested `Request`): OpenAPI schema names come from the type name, and duplicates silently collide in the generated frontend types. Add `.RequireAuthorization()` unless the endpoint is explicitly public, and `.RequireRateLimiting(RateLimitPolicies.Auth)` for credential endpoints.
5. **Persistence**: if the schema changed, use the `ef-migration` skill.
6. **Tests**:
   - Unit-test domain logic and validators in `tests/CoinBucket.Modules.<M>.UnitTests`.
   - Integration tests in `tests/CoinBucket.IntegrationTests`: cover the happy path, 401 when auth is required, and at least one 4xx failure. Use `factory.CreateHttpsClient()` and the existing `[Collection(ApiCollection.Name)]`.
7. **Frontend contract**: if the API shape changed, note that `cd frontend && npm run gen:api` must run (the API must be running) and update the hooks in `frontend/src/features/<feature>/api`.
8. **Verify**: `dotnet build backend/CoinBucket.slnx`, then `dotnet test backend/CoinBucket.slnx`. Integration tests need Docker; if Docker is unavailable, run the unit and architecture test projects and say so.

## Checklist before done
- [ ] Handler and endpoint are `internal sealed`; no cross-module references except `.Contracts`
- [ ] No business exceptions; errors have stable codes
- [ ] Money uses `decimal`; times are `DateTimeOffset` from `TimeProvider`
- [ ] OpenAPI metadata is complete; auth is applied
- [ ] Tests are added and green; the architecture tests still pass
