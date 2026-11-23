using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.Users;

namespace CoinBucket.Modules.Identity.Application.Auth.LoginHistory;

/// <summary>One recorded sign-in attempt (SEC-003).</summary>
public sealed record LoginAttemptDto(
    Guid Id,
    DateTimeOffset At,
    string Email,
    string? Ip,
    string? DeviceName,
    string? Browser,
    string? Os,
    bool Success,
    string? FailureReason
);

/// <summary>Paged login history of the caller, covering the retained window (at least 90 days).</summary>
public sealed record GetLoginHistoryQuery(Guid UserId, int Page = 1, int PageSize = 20)
    : IQuery<PagedResult<LoginAttemptDto>>;

internal sealed class GetLoginHistoryHandler(ILoginAttemptRepository loginAttempts, TimeProvider timeProvider)
    : IQueryHandler<GetLoginHistoryQuery, PagedResult<LoginAttemptDto>>
{
    /// <summary>The history window shown in the UI. Rows are retained longer for auditing.</summary>
    private static readonly TimeSpan Window = TimeSpan.FromDays(90);

    public async Task<Result<PagedResult<LoginAttemptDto>>> Handle(
        GetLoginHistoryQuery query,
        CancellationToken cancellationToken
    )
    {
        // Clamp so a missing or hostile query string can never produce a negative Skip/Take.
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var (items, totalCount) = await loginAttempts.GetHistoryAsync(
            query.UserId,
            timeProvider.GetUtcNow().Subtract(Window),
            page,
            pageSize,
            cancellationToken
        );

        var dtos = items
            .Select(a => new LoginAttemptDto(
                a.Id,
                a.At,
                a.Email,
                a.Ip,
                a.DeviceName,
                a.Browser,
                a.Os,
                a.Success,
                a.FailureReason
            ))
            .ToList();

        return new PagedResult<LoginAttemptDto>(dtos, page, pageSize, totalCount);
    }
}
