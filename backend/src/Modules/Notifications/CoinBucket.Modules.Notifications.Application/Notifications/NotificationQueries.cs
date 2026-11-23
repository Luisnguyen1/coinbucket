using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Notifications.Application.Abstractions;
using CoinBucket.Modules.Notifications.Domain;
using CoinBucket.Modules.Notifications.Domain.Notifications;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Notifications.Application.Notifications;

public sealed record GetNotificationsQuery(
    Guid UserId,
    int Page = 1,
    int PageSize = 20,
    bool UnreadOnly = false,
    bool UnreadFirst = true
) : IQuery<PagedResult<NotificationDto>>;

internal sealed class GetNotificationsValidator : AbstractValidator<GetNotificationsQuery>
{
    public GetNotificationsValidator()
    {
        RuleFor(q => q.Page).GreaterThanOrEqualTo(1);
        RuleFor(q => q.PageSize).InclusiveBetween(1, 100);
    }
}

internal sealed class GetNotificationsHandler(INotificationsDbContext db)
    : IQueryHandler<GetNotificationsQuery, PagedResult<NotificationDto>>
{
    public async Task<Result<PagedResult<NotificationDto>>> Handle(
        GetNotificationsQuery query,
        CancellationToken cancellationToken
    )
    {
        var notifications = db.Notifications.AsNoTracking().Where(n => n.UserId == query.UserId);

        if (query.UnreadOnly)
        {
            notifications = notifications.Where(n => n.ReadAt == null);
        }

        // Unread first (bell icon), newest within each group (NTF-002).
        var ordered = query.UnreadFirst
            ? notifications.OrderByDescending(n => n.ReadAt == null).ThenByDescending(n => n.CreatedAt)
            : notifications.OrderByDescending(n => n.CreatedAt);

        var total = await ordered.CountAsync(cancellationToken);
        var items = await ordered
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(n => new NotificationDto(n.Id, n.Type, n.Category, n.Title, n.Body, n.Data, n.ReadAt, n.CreatedAt))
            .ToListAsync(cancellationToken);

        return new PagedResult<NotificationDto>(items, query.Page, query.PageSize, total);
    }
}

public sealed record GetUnreadCountQuery(Guid UserId) : IQuery<int>;

internal sealed class GetUnreadCountHandler(INotificationsDbContext db) : IQueryHandler<GetUnreadCountQuery, int>
{
    public async Task<Result<int>> Handle(GetUnreadCountQuery query, CancellationToken cancellationToken) =>
        await db
            .Notifications.AsNoTracking()
            .CountAsync(n => n.UserId == query.UserId && n.ReadAt == null, cancellationToken);
}
