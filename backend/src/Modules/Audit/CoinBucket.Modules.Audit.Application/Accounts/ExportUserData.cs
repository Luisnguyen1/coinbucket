using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Audit.Application.Abstractions;
using CoinBucket.Modules.Audit.Application.AuditTrail;
using CoinBucket.Modules.Identity.Contracts;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Audit.Application.Accounts;

public sealed record GetUserDataExportQuery(Guid UserId) : IQuery<UserDataExportDto>;

/// <summary>
/// One section of the user data export archive. Present sections contain data; the manifest section
/// lists modules that will contribute in later waves (extensible by design).
/// </summary>
public sealed record UserDataExportSection(string Module, string Name, string? Json)
{
    public static UserDataExportSection FromJson(string module, string name, string json) => new(module, name, json);
}

public sealed record UserDataExportDto(
    Guid UserId,
    DateTimeOffset GeneratedAt,
    IReadOnlyList<UserDataExportSection> Sections,
    IReadOnlyList<AuditEntryDto> AuditEntries,
    IReadOnlyList<string> PendingModules
);

/// <summary>
/// GDPR/PDPD data export (AUD-003), served by the Audit module as the natural orchestrator: it owns the
/// user's audit trail and aggregates the other modules' contributions through their Contracts.
/// Today only Identity preferences are pullable cross-module; every other module appears in
/// <see cref="UserDataExportDto.PendingModules"/> until it exposes an export API — the archive is
/// honest about what it contains.
/// </summary>
internal sealed class GetUserDataExportHandler(
    IAuditDbContext db,
    TimeProvider timeProvider,
    IIdentityApi? identityApi = null
) : IQueryHandler<GetUserDataExportQuery, UserDataExportDto>
{
    /// <summary>Modules that will add sections once they expose export data through their Contracts.</summary>
    internal static readonly string[] ModulesPendingExport =
    [
        "Kyc: verification status and tier history",
        "Wallet: balances and ledger entries",
        "Trading: orders and fills",
        "Notifications: notification history",
    ];

    public async Task<Result<UserDataExportDto>> Handle(
        GetUserDataExportQuery query,
        CancellationToken cancellationToken
    )
    {
        var entries = await db
            .AuditEntries.AsNoTracking()
            .Where(e => e.ActorUserId == query.UserId || e.SubjectId == query.UserId)
            .OrderBy(e => e.Id)
            .Select(AuditEntryDto.Projection)
            .ToListAsync(cancellationToken);

        var sections = new List<UserDataExportSection>
        {
            await TryGetPreferencesAsync(query.UserId, cancellationToken),
        };

        return new UserDataExportDto(query.UserId, timeProvider.GetUtcNow(), sections, entries, ModulesPendingExport);
    }

    private async Task<UserDataExportSection> TryGetPreferencesAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (identityApi is null)
        {
            return new UserDataExportSection("identity", "preferences", null);
        }

        var preferences = await identityApi.GetUserPreferencesAsync(userId, cancellationToken);
        return new UserDataExportSection(
            "identity",
            "preferences",
            preferences is null
                ? null
                : $"{{\"preferredCurrency\":\"{preferences.PreferredCurrency}\",\"language\":\"{preferences.Language}\",\"theme\":\"{preferences.Theme}\",\"timeZone\":\"{preferences.TimeZone}\"}}"
        );
    }
}
