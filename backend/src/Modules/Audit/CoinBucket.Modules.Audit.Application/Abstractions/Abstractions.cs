using CoinBucket.Modules.Audit.Domain.AuditTrail;
using CoinBucket.Modules.Audit.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Audit.Application.Abstractions;

/// <summary>
/// Verifies the caller's password before account closure (AUD-003). The Audit module cannot verify
/// passwords itself (Identity owns credentials and is reachable only through its Contracts, which do
/// not expose password checks yet). The default implementation denies closure; the orchestrator wires
/// the real check at integration — see docs/adr/0008-kyc-provider.md and the module README notes.
/// </summary>
public interface IAccountPasswordVerifier
{
    Task<bool> VerifyAsync(Guid userId, string password, CancellationToken cancellationToken = default);
}

/// <summary>The Audit module's unit of work.</summary>
public interface IAuditDbContext
{
    DbSet<AuditEntry> AuditEntries { get; }

    DbSet<UserAnonymization> UserAnonymizations { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
