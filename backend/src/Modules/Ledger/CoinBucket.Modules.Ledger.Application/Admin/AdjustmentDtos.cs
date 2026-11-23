using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Ledger.Domain.Adjustments;

namespace CoinBucket.Modules.Ledger.Application.Admin;

/// <summary>
/// Adjustment DTO for staff. Amounts serialize as strings per ADR-0005 (JS number precision);
/// the wire form keeps the decimal exactly as stored.
/// </summary>
public sealed record AdjustmentDto(
    Guid Id,
    Guid TargetUserId,
    string AssetCode,
    string Amount,
    string Reason,
    string TicketRef,
    string Status,
    Guid CreatedBy,
    DateTimeOffset CreatedAt,
    Guid? DecidedBy,
    DateTimeOffset? DecidedAt,
    Guid? AppliedEntryId,
    string? FailureReason
);

public static class AdjustmentDtoMapper
{
    public static AdjustmentDto ToDto(this Adjustment adjustment) =>
        new(
            adjustment.Id,
            adjustment.TargetUserId,
            adjustment.AssetCode,
            adjustment.Amount.ToString("0.##############################"),
            adjustment.Reason,
            adjustment.TicketRef,
            adjustment.Status.ToString().ToLowerInvariant(),
            adjustment.CreatedBy,
            adjustment.CreatedAt,
            adjustment.DecidedBy,
            adjustment.DecidedAt,
            adjustment.AppliedEntryId,
            adjustment.FailureReason
        );

    public static readonly IReadOnlyList<string> KnownStatuses =
    [
        "pending",
        "approved",
        "rejected",
        "applied",
        "failed",
    ];

    public static AdjustmentStatus? ParseStatus(string? status)
    {
        if (status is null)
        {
            return null;
        }

        return status.Trim().ToLowerInvariant() switch
        {
            "pending" => AdjustmentStatus.Pending,
            "approved" => AdjustmentStatus.Approved,
            "rejected" => AdjustmentStatus.Rejected,
            "applied" => AdjustmentStatus.Applied,
            "failed" => AdjustmentStatus.Failed,
            _ => throw new ArgumentException($"Unknown adjustment status '{status}'."),
        };
    }
}
