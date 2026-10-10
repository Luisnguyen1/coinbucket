# 0001. Modular monolith on ASP.NET Core 10

- **Status:** Accepted
- **Date:** 2026-10-10
- **Deciders:** Founding team

## Context

CoinBucket will grow from a market data site (P1) into a full exchange with trading, custody and compliance (P3–P4). The team is small at the start, the domain boundaries are still being discovered, and operational maturity (on-call, distributed tracing, multi-service deploys) is limited. At the same time, some parts — notably the matching engine and custody — will eventually need independent scaling and stricter isolation.

## Decision

Build a **modular monolith** in C# / .NET 10:

- One host (`CoinBucket.Api`) composes all modules; one deployable.
- Each business capability is a module under `backend/src/Modules/<Name>/` split into four projects: `Domain`, `Application`, `Infrastructure`, `Contracts`.
- Modules communicate only through their `Contracts` (public interfaces, DTOs, integration events). No shared tables; each module owns a Postgres schema and its own `DbContext`.
- Boundaries are enforced automatically by **NetArchTest** rules in `CoinBucket.ArchitectureTests`, run in CI.
- Shared technical code lives in `BuildingBlocks.*` and must stay free of business logic.

## Consequences

- ✅ Simple local development, debugging and deployment; one CI pipeline.
- ✅ Refactoring across modules is cheap while boundaries are still moving.
- ✅ Clear extraction path: a module with clean Contracts can become a service (HTTP/gRPC + broker) with limited changes.
- ⚠️ Requires discipline — the architecture tests are the safety net and must not be weakened.
- ⚠️ A single process shares failure domain and resources; heavy workloads (matching engine) will be extracted before trading goes live (see ADR-0006).
- ⚠️ Four projects per module adds some ceremony; a Claude Code skill scaffolds new modules.

## Alternatives considered

- **Microservices from day one** — high operational cost, distributed transactions and eventual consistency everywhere before we even know the boundaries.
- **Single layered project** — fastest start but boundaries erode quickly, making later extraction expensive.
- **Vertical slices without module projects** — good for feature cohesion, but weaker compile-time isolation between business areas; we still use slice-style organization *inside* each module's Application layer.
