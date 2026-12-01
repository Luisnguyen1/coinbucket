using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;

namespace CoinBucket.Modules.Identity.Application.Auth.LoginHistory;

public sealed record LoginAttemptDto(
    DateTimeOffset OccurredAt,
    bool Succeeded,
    string? FailureReason,
    string Method,
    string? DeviceName,
    string? IpAddress,
    string? Country,
    string? City
);

public sealed record GetLoginHistoryQuery(Guid UserId, int Page = 1, int PageSize = 20)
    : IQuery<PagedResult<LoginAttemptDto>>;

internal sealed class GetLoginHistoryHandler(ILoginAttemptRepository loginAttempts, TimeProvider timeProvider)
    : IQueryHandler<GetLoginHistoryQuery, PagedResult<LoginAttemptDto>>
{
    private static readonly TimeSpan Window = TimeSpan.FromDays(90);

    public async Task<Result<PagedResult<LoginAttemptDto>>> Handle(
        GetLoginHistoryQuery query,
        CancellationToken cancellationToken
    )
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = Math.Clamp(query.PageSize, 1, 50);
        var since = timeProvider.GetUtcNow() - Window;

        var (items, totalCount) = await loginAttempts.GetHistoryAsync(
            query.UserId,
            since,
            page,
            pageSize,
            cancellationToken
        );

        var dtos = items
            .Select(a => new LoginAttemptDto(
                a.OccurredAt,
                a.Succeeded,
                a.FailureReason,
                a.Method,
                a.DeviceName,
                a.IpAddress,
                a.Country,
                a.City
            ))
            .ToList();

        return new PagedResult<LoginAttemptDto>(dtos, page, pageSize, totalCount);
    }
}
