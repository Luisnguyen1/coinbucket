using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Admin;
using CoinBucket.Modules.Identity.Domain.Users;
using CoinBucket.Modules.Notifications.Contracts;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace CoinBucket.Modules.Identity.UnitTests.Application;

/// <summary>Stands still at a fixed instant so freeze horizons are deterministic.</summary>
internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}

public class AdminUserValidatorTests
{
    [Fact]
    public void Freeze_reason_must_be_2_to_500_characters()
    {
        var validator = new FreezeUserValidator();

        validator.Validate(new FreezeUserCommand(Guid.NewGuid(), Guid.NewGuid(), "ok")).IsValid.ShouldBeTrue();
        validator
            .Validate(new FreezeUserCommand(Guid.NewGuid(), Guid.NewGuid(), new string('x', 500)))
            .IsValid.ShouldBeTrue();
        validator.Validate(new FreezeUserCommand(Guid.NewGuid(), Guid.NewGuid(), "x")).IsValid.ShouldBeFalse();
        validator
            .Validate(new FreezeUserCommand(Guid.NewGuid(), Guid.NewGuid(), new string('x', 501)))
            .IsValid.ShouldBeFalse();
        validator.Validate(new FreezeUserCommand(Guid.NewGuid(), Guid.NewGuid(), "")).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void Unfreeze_reason_follows_the_same_rules_as_freeze()
    {
        var validator = new UnfreezeUserValidator();

        validator.Validate(new UnfreezeUserCommand(Guid.NewGuid(), Guid.NewGuid(), "ok")).IsValid.ShouldBeTrue();
        validator.Validate(new UnfreezeUserCommand(Guid.NewGuid(), Guid.NewGuid(), "x")).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void Force_logout_reason_is_optional_but_capped()
    {
        var validator = new ForceLogoutUserValidator();

        validator.Validate(new ForceLogoutUserCommand(Guid.NewGuid(), Guid.NewGuid())).IsValid.ShouldBeTrue();
        validator.Validate(new ForceLogoutUserCommand(Guid.NewGuid(), Guid.NewGuid(), "ok")).IsValid.ShouldBeTrue();
        validator
            .Validate(new ForceLogoutUserCommand(Guid.NewGuid(), Guid.NewGuid(), new string('x', 501)))
            .IsValid.ShouldBeFalse();
    }

    [Fact]
    public void Search_paging_must_be_within_bounds()
    {
        var validator = new GetAdminUsersValidator();

        validator.Validate(new GetAdminUsersQuery()).IsValid.ShouldBeTrue();
        validator.Validate(new GetAdminUsersQuery("alice", 2, 50)).IsValid.ShouldBeTrue();
        validator.Validate(new GetAdminUsersQuery("x", 0, 20)).IsValid.ShouldBeFalse();
        validator.Validate(new GetAdminUsersQuery("x", 1, 0)).IsValid.ShouldBeFalse();
        validator.Validate(new GetAdminUsersQuery("x", 1, 101)).IsValid.ShouldBeFalse();
    }
}

public class FreezeUserHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 11, 12, 0, 0, TimeSpan.Zero);

    private static UserManager<User> CreateUserManager() =>
        Substitute.For<UserManager<User>>(
            Substitute.For<IUserStore<User>>(),
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null
        );

    [Fact]
    public async Task Freeze_sets_far_future_lockout_revokes_sessions_audits_and_notifies()
    {
        var adminId = Guid.NewGuid();
        var target = User.Create("target@example.com", "Target", Now);
        var userManager = CreateUserManager();
        userManager.FindByIdAsync(target.Id.ToString()).Returns(target);
        userManager.UpdateAsync(Arg.Any<User>()).Returns(IdentityResult.Success);
        var refreshTokens = Substitute.For<IRefreshTokenRepository>();
        var auditLog = Substitute.For<IAuditLog>();
        var notifications = Substitute.For<INotificationsApi>();
        var handler = new FreezeUserHandler(
            userManager,
            refreshTokens,
            Substitute.For<ISessionRevocationList>(),
            auditLog,
            notifications,
            new FixedTimeProvider(Now),
            NullLogger<FreezeUserHandler>.Instance
        );

        var result = await handler.Handle(
            new FreezeUserCommand(adminId, target.Id, "Suspected fraud"),
            TestContext.Current.CancellationToken
        );

        result.IsSuccess.ShouldBeTrue();
        result.Value.LockedOut.ShouldBeTrue();
        target.LockoutEnd.ShouldNotBeNull();
        target.LockoutEnd.Value.ShouldBeGreaterThan(Now.AddYears(99));
        await refreshTokens
            .Received()
            .RevokeAllForUserAsync(target.Id, Now, RevokedReason.RevokeAll, null, Arg.Any<CancellationToken>());
        await auditLog
            .Received()
            .AppendAsync(
                Arg.Is<AuditEntryInput>(entry =>
                    entry.Action == "Identity.UserFrozen"
                    && entry.ActorType == AuditActorType.Admin
                    && entry.ActorUserId == adminId
                    && entry.SubjectId == target.Id
                ),
                Arg.Any<CancellationToken>()
            );
        await notifications
            .Received()
            .NotifyUserAsync(
                Arg.Is<UserNotificationRequest>(request =>
                    request.UserId == target.Id
                    && request.Type == "identity.account.frozen"
                    && request.Category == NotificationCategory.Security
                    && request.Title == "Tài khoản bị đóng băng" // Vietnamese first (default language)
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Freeze_of_an_unknown_user_returns_UserNotFound()
    {
        var handler = new FreezeUserHandler(
            CreateUserManager(),
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<ISessionRevocationList>(),
            Substitute.For<IAuditLog>(),
            Substitute.For<INotificationsApi>(),
            new FixedTimeProvider(Now),
            NullLogger<FreezeUserHandler>.Instance
        );

        var result = await handler.Handle(
            new FreezeUserCommand(Guid.NewGuid(), Guid.NewGuid(), "reason"),
            TestContext.Current.CancellationToken
        );

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("Identity.UserNotFound");
    }

    [Fact]
    public async Task Freeze_of_the_calling_admin_returns_CannotFreezeSelf()
    {
        var admin = User.Create("admin@example.com", "Admin", Now);
        var userManager = CreateUserManager();
        userManager.FindByIdAsync(admin.Id.ToString()).Returns(admin);
        var handler = new FreezeUserHandler(
            userManager,
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<ISessionRevocationList>(),
            Substitute.For<IAuditLog>(),
            Substitute.For<INotificationsApi>(),
            new FixedTimeProvider(Now),
            NullLogger<FreezeUserHandler>.Instance
        );

        var result = await handler.Handle(
            new FreezeUserCommand(admin.Id, admin.Id, "reason"),
            TestContext.Current.CancellationToken
        );

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("Identity.CannotFreezeSelf");
        admin.LockoutEnd.ShouldBeNull();
    }

    [Fact]
    public async Task Freeze_succeeds_even_when_the_notification_cannot_be_delivered()
    {
        var target = User.Create("target@example.com", "Target", Now);
        var userManager = CreateUserManager();
        userManager.FindByIdAsync(target.Id.ToString()).Returns(target);
        userManager.UpdateAsync(Arg.Any<User>()).Returns(IdentityResult.Success);
        var notifications = Substitute.For<INotificationsApi>();
        notifications
            .NotifyUserAsync(Arg.Any<UserNotificationRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("hub down"));
        var handler = new FreezeUserHandler(
            userManager,
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<ISessionRevocationList>(),
            Substitute.For<IAuditLog>(),
            notifications,
            new FixedTimeProvider(Now),
            NullLogger<FreezeUserHandler>.Instance
        );

        var result = await handler.Handle(
            new FreezeUserCommand(Guid.NewGuid(), target.Id, "reason"),
            TestContext.Current.CancellationToken
        );

        result.IsSuccess.ShouldBeTrue();
        target.LockoutEnd.ShouldNotBeNull();
    }
}

public class UnfreezeUserHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 11, 12, 0, 0, TimeSpan.Zero);

    private static UserManager<User> CreateUserManager() =>
        Substitute.For<UserManager<User>>(
            Substitute.For<IUserStore<User>>(),
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null
        );

    [Fact]
    public async Task Unfreeze_clears_the_lockout_audits_and_notifies()
    {
        var adminId = Guid.NewGuid();
        var target = User.Create("target@example.com", "Target", Now);
        target.Freeze(Now.AddYears(100));
        var userManager = CreateUserManager();
        userManager.FindByIdAsync(target.Id.ToString()).Returns(target);
        userManager.UpdateAsync(Arg.Any<User>()).Returns(IdentityResult.Success);
        var auditLog = Substitute.For<IAuditLog>();
        var notifications = Substitute.For<INotificationsApi>();
        var handler = new UnfreezeUserHandler(
            userManager,
            auditLog,
            notifications,
            new FixedTimeProvider(Now),
            NullLogger<UnfreezeUserHandler>.Instance
        );

        var result = await handler.Handle(
            new UnfreezeUserCommand(adminId, target.Id, "False positive"),
            TestContext.Current.CancellationToken
        );

        result.IsSuccess.ShouldBeTrue();
        result.Value.LockedOut.ShouldBeFalse();
        target.LockoutEnd.ShouldBeNull();
        await auditLog
            .Received()
            .AppendAsync(
                Arg.Is<AuditEntryInput>(entry =>
                    entry.Action == "Identity.UserUnfrozen" && entry.ActorUserId == adminId
                ),
                Arg.Any<CancellationToken>()
            );
        await notifications
            .Received()
            .NotifyUserAsync(
                Arg.Is<UserNotificationRequest>(request =>
                    request.Type == "identity.account.unfrozen" && request.Title == "Tài khoản đã được mở băng"
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Unfreeze_of_an_unknown_user_returns_UserNotFound()
    {
        var handler = new UnfreezeUserHandler(
            CreateUserManager(),
            Substitute.For<IAuditLog>(),
            Substitute.For<INotificationsApi>(),
            new FixedTimeProvider(Now),
            NullLogger<UnfreezeUserHandler>.Instance
        );

        var result = await handler.Handle(
            new UnfreezeUserCommand(Guid.NewGuid(), Guid.NewGuid(), "reason"),
            TestContext.Current.CancellationToken
        );

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("Identity.UserNotFound");
    }
}

public class ForceLogoutUserHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 11, 12, 0, 0, TimeSpan.Zero);

    private static UserManager<User> CreateUserManager() =>
        Substitute.For<UserManager<User>>(
            Substitute.For<IUserStore<User>>(),
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null
        );

    [Fact]
    public async Task Force_logout_revokes_all_sessions_and_audits()
    {
        var adminId = Guid.NewGuid();
        var target = User.Create("target@example.com", "Target", Now);
        var userManager = CreateUserManager();
        userManager.FindByIdAsync(target.Id.ToString()).Returns(target);
        var refreshTokens = Substitute.For<IRefreshTokenRepository>();
        var auditLog = Substitute.For<IAuditLog>();
        var handler = new ForceLogoutUserHandler(
            userManager,
            refreshTokens,
            Substitute.For<ISessionRevocationList>(),
            auditLog,
            new FixedTimeProvider(Now)
        );

        var result = await handler.Handle(
            new ForceLogoutUserCommand(adminId, target.Id, "Compromised device"),
            TestContext.Current.CancellationToken
        );

        result.IsSuccess.ShouldBeTrue();
        result.Value.Id.ShouldBe(target.Id);
        await refreshTokens
            .Received()
            .RevokeAllForUserAsync(target.Id, Now, RevokedReason.RevokeAll, null, Arg.Any<CancellationToken>());
        await auditLog
            .Received()
            .AppendAsync(
                Arg.Is<AuditEntryInput>(entry =>
                    entry.Action == "Identity.UserForceLogout" && entry.ActorUserId == adminId
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Force_logout_of_an_unknown_user_returns_UserNotFound()
    {
        var handler = new ForceLogoutUserHandler(
            CreateUserManager(),
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<ISessionRevocationList>(),
            Substitute.For<IAuditLog>(),
            new FixedTimeProvider(Now)
        );

        var result = await handler.Handle(
            new ForceLogoutUserCommand(Guid.NewGuid(), Guid.NewGuid()),
            TestContext.Current.CancellationToken
        );

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("Identity.UserNotFound");
    }
}
