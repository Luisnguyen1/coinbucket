using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Identity.Application.Admin;

/// <summary>One row of the admin user-search table (ADM-002).</summary>
public sealed record AdminUserSummaryDto(
    Guid Id,
    string Email,
    string DisplayName,
    bool EmailConfirmed,
    bool TwoFactorEnabled,
    bool LockedOut,
    DateTimeOffset CreatedAt
)
{
    public static AdminUserSummaryDto From(User user, DateTimeOffset now) =>
        new(
            user.Id,
            user.Email!,
            user.DisplayName,
            user.EmailConfirmed,
            user.TwoFactorEnabled,
            user.LockoutEnd.HasValue && user.LockoutEnd.Value > now,
            user.CreatedAt
        );
}

/// <summary>
/// Case-insensitive search over email and display name, newest accounts first (ADM-002).
/// </summary>
public sealed record GetAdminUsersQuery(string? Search = null, int Page = 1, int PageSize = 20)
    : IQuery<PagedResult<AdminUserSummaryDto>>;

internal sealed class GetAdminUsersValidator : AbstractValidator<GetAdminUsersQuery>
{
    public GetAdminUsersValidator()
    {
        RuleFor(query => query.Search).MaximumLength(256);
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}

internal sealed class GetAdminUsersHandler(UserManager<User> userManager, TimeProvider timeProvider)
    : IQueryHandler<GetAdminUsersQuery, PagedResult<AdminUserSummaryDto>>
{
    public async Task<Result<PagedResult<AdminUserSummaryDto>>> Handle(
        GetAdminUsersQuery query,
        CancellationToken cancellationToken
    )
    {
        var now = timeProvider.GetUtcNow();
        var term = query.Search?.Trim().ToLowerInvariant();

        IQueryable<User> users = userManager.Users.AsNoTracking();
        if (!string.IsNullOrEmpty(term))
        {
            users = users.Where(u => u.Email!.ToLower().Contains(term) || u.DisplayName.ToLower().Contains(term));
        }

        var totalCount = await users.CountAsync(cancellationToken);
        var items = await users
            .OrderByDescending(u => u.CreatedAt)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(u => new AdminUserSummaryDto(
                u.Id,
                u.Email!,
                u.DisplayName,
                u.EmailConfirmed,
                u.TwoFactorEnabled,
                u.LockoutEnd != null && u.LockoutEnd > now,
                u.CreatedAt
            ))
            .ToListAsync(cancellationToken);

        return new PagedResult<AdminUserSummaryDto>(items, query.Page, query.PageSize, totalCount);
    }
}

/// <summary>Full admin view of one account: profile, security posture and roles (ADM-002).</summary>
public sealed record AdminUserDetailDto(
    Guid Id,
    string Email,
    string DisplayName,
    bool EmailConfirmed,
    bool TwoFactorEnabled,
    bool LockedOut,
    DateTimeOffset? LockoutEnd,
    string PreferredCurrency,
    string Language,
    string Theme,
    string TimeZone,
    DateTimeOffset CreatedAt,
    int ActiveSessionCount,
    DateTimeOffset? LastLoginAt,
    IReadOnlyList<string> Roles
);

public sealed record GetAdminUserDetailQuery(Guid UserId) : IQuery<AdminUserDetailDto>;

internal sealed class GetAdminUserDetailHandler(
    UserManager<User> userManager,
    IRefreshTokenRepository refreshTokens,
    ILoginAttemptRepository loginAttempts,
    TimeProvider timeProvider
) : IQueryHandler<GetAdminUserDetailQuery, AdminUserDetailDto>
{
    public async Task<Result<AdminUserDetailDto>> Handle(
        GetAdminUserDetailQuery query,
        CancellationToken cancellationToken
    )
    {
        var user = await userManager.FindByIdAsync(query.UserId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        var now = timeProvider.GetUtcNow();
        var roles = await userManager.GetRolesAsync(user);
        var activeSessions = await refreshTokens.CountActiveForUserAsync(user.Id, cancellationToken);
        var (history, _) = await loginAttempts.GetHistoryAsync(
            user.Id,
            DateTimeOffset.MinValue,
            1,
            200,
            cancellationToken
        );
        var lastLoginAt = history.FirstOrDefault(a => a.Succeeded)?.OccurredAt;

        return new AdminUserDetailDto(
            user.Id,
            user.Email!,
            user.DisplayName,
            user.EmailConfirmed,
            user.TwoFactorEnabled,
            user.LockoutEnd.HasValue && user.LockoutEnd.Value > now,
            user.LockoutEnd,
            user.PreferredCurrency.ToString().ToLowerInvariant(),
            user.Language.ToString().ToLowerInvariant(),
            user.Theme.ToString().ToLowerInvariant(),
            user.TimeZone,
            user.CreatedAt,
            activeSessions,
            lastLoginAt,
            [.. roles.OrderBy(r => r, StringComparer.Ordinal)]
        );
    }
}
