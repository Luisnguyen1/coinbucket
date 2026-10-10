# 0003. In-house CQRS abstractions instead of MediatR

- **Status:** Accepted
- **Date:** 2026-10-10

## Context

We want commands/queries with cross-cutting behavior (validation, logging, later transactions/outbox) and thin endpoints. MediatR used to be the default in .NET, but since 2025 its newer versions are commercially licensed. We need very little of its functionality.

## Decision

Implement a minimal set of abstractions in `BuildingBlocks.Application`:

```csharp
public interface ICommand<TResult>;
public interface IQuery<TResult>;

public interface ICommandHandler<in TCommand, TResult> where TCommand : ICommand<TResult>
{
    Task<Result<TResult>> Handle(TCommand command, CancellationToken ct);
}

public interface IQueryHandler<in TQuery, TResult> where TQuery : IQuery<TResult>
{
    Task<Result<TResult>> Handle(TQuery query, CancellationToken ct);
}
```

- Handlers are registered with **Scrutor** assembly scanning per module.
- Cross-cutting behavior is added with Scrutor **decorators** (e.g. a validation decorator running FluentValidation validators).
- Endpoints inject the specific handler interface directly — no runtime dispatcher, no reflection on the hot path.
- Expected failures are returned as `Result`/`Error` (not exceptions) and mapped to `ProblemDetails` at the endpoint.

## Consequences

- ✅ No licensing risk; a small amount of code we fully understand.
- ✅ Explicit dependencies in endpoints make handlers easy to find and test.
- ⚠️ No notification/pipeline ecosystem out of the box — integration events use our own small publisher; new decorators are written by us.
- ⚠️ Scanning conventions must be followed — documented in `AGENTS.md` and the endpoint scaffolding skill.

## Alternatives considered

- **MediatR (commercial)** — works, but license cost/compliance for a dependency we barely need.
- **Wolverine** — powerful (messaging, outbox) but a larger framework to learn; reconsider when we introduce a broker.
- **Mediator (source generator, MIT)** — viable; our hand-rolled version avoids any dependency.
