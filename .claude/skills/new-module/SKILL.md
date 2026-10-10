---
name: new-module
description: Scaffold a new backend module in the CoinBucket modular monolith (e.g. Trading, Wallet, Kyc, Notifications) with Domain/Application/Infrastructure/Contracts projects, its own Postgres schema and DbContext, DI wiring, initial migration and architecture-test registration. Use when a feature needs a new bounded context.
---

# Scaffold a new module

Use the **Market** module as the template: `backend/src/Modules/Market/`. Replace `<M>` with the PascalCase module name (e.g. `Trading`) and `<m>` with the lowercase schema name (e.g. `trading`).

## Steps

1. **Confirm the boundary**: write 2–3 sentences on what the module owns (data + behavior) and what it consumes from other modules (only through their `.Contracts`). If unsure, check `docs/architecture.md` (module map) and ask the user.
2. **Create projects** (from `backend/`):
   ```bash
   for p in Domain Application Infrastructure Contracts; do
     dotnet new classlib -n CoinBucket.Modules.<M>.$p -o src/Modules/<M>/CoinBucket.Modules.<M>.$p --no-restore
     rm src/Modules/<M>/CoinBucket.Modules.<M>.$p/Class1.cs
   done
   dotnet sln CoinBucket.slnx add src/Modules/<M>/*/*.csproj
   ```
   Then replace each `.csproj` body with the Market equivalent: TargetFramework, Nullable and similar come from `Directory.Build.props`, and package **versions** live in `Directory.Packages.props`. Never put a `Version=` on a `PackageReference`.
3. **References** (copy from Market):
   - Domain → BuildingBlocks.Domain
   - Contracts → BuildingBlocks.Application
   - Application → BuildingBlocks.Application, own Domain, own Contracts (+ other modules' **Contracts** only)
   - Infrastructure → BuildingBlocks.Infrastructure, own Application (+ `Microsoft.EntityFrameworkCore.Design` with `PrivateAssets="all"`)
   - `Api/CoinBucket.Api.csproj` → the new Infrastructure project
4. **Code skeleton**:
   - `Domain/<M>Errors.cs`
   - `Application/Abstractions/I<M>DbContext.cs` and `Application/DependencyInjection.cs` (`Add<M>Application()` calling `AddModuleApplication(assembly)`)
   - `Infrastructure/Database/<M>DbContext.cs` with `public const string Schema = "<m>";`, `HasDefaultSchema(Schema)`, and decimal precision (38,18) in `ConfigureConventions`
   - `Infrastructure/<M>Module.cs` with `Add<M>Module(IServiceCollection, IConfiguration)`: `AddModuleDbContext<<M>DbContext>(configuration, <M>DbContext.Schema)`, the `I<M>DbContext` registration, `Add<M>Application()`, and `AddEndpoints(typeof(<M>Module).Assembly)`
   - `Contracts/I<M>Api.cs` if other modules need synchronous reads
5. **Wire up the host** in `backend/src/Api/CoinBucket.Api/Program.cs`: call `builder.Services.Add<M>Module(builder.Configuration);` and add `await app.MigrateDatabaseAsync<<M>DbContext>();` inside the migrate-on-startup block.
6. **Architecture tests**: add `"<M>"` to `ModuleNames` in `backend/tests/CoinBucket.ArchitectureTests/ModuleBoundaryTests.cs`.
7. **Initial migration**: use the `ef-migration` skill (`-c <M>DbContext`).
8. **Docs**: add the module to the module map in `docs/architecture.md`. If the boundary was a real decision, add an ADR.
9. **Verify**: `dotnet build backend/CoinBucket.slnx && dotnet test backend/tests/CoinBucket.ArchitectureTests`.
