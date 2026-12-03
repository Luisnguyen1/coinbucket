using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Security;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Auth.External;

public enum ExternalLoginMode
{
    Login,
    Link,
}

/// <summary>
/// A provider identity as asserted by the provider. <see cref="Mode"/> decides whether the identity
/// signs in (creating an account when the email is new and verified), or is linked to
/// <see cref="Ticket"/>'s user.
/// </summary>
public sealed record ExternalLoginCommand(
    string Provider,
    string ProviderKey,
    string? Email,
    bool EmailVerified,
    string? DisplayName,
    ExternalLoginMode Mode,
    string? Ticket = null
) : ICommand<ExternalLoginResult>;

/// <summary>
/// <see cref="Session"/> is null for a link, because the user already has one, and for a sign-in that
/// still owes a second factor (<see cref="Challenge"/>).
/// </summary>
public sealed record ExternalLoginResult(
    AuthResult? Session,
    Guid UserId,
    bool Linked,
    TwoFactorChallenge? Challenge = null
);

internal sealed class ExternalLoginValidator : AbstractValidator<ExternalLoginCommand>
{
    public ExternalLoginValidator()
    {
        RuleFor(c => c.Provider).NotEmpty().MaximumLength(64);
        RuleFor(c => c.ProviderKey).NotEmpty().MaximumLength(256);
        RuleFor(c => c.Ticket).NotEmpty().When(c => c.Mode == ExternalLoginMode.Link);
    }
}

internal sealed class ExternalLoginHandler(
    UserManager<User> userManager,
    AuthSessionFactory sessions,
    IRefreshTokenRepository refreshTokens,
    IExternalLinkTicketStore tickets,
    ITwoFactorChallengeStore twoFactorChallenges,
    IPasskeyCredentialRepository passkeyCredentials,
    IEventBus eventBus,
    SecurityEventPublisher security,
    ILoginAuditor loginAuditor,
    IClientContext clientContext,
    IGeoIpLocator geoIpLocator,
    TimeProvider timeProvider
) : ICommandHandler<ExternalLoginCommand, ExternalLoginResult>
{
    public async Task<Result<ExternalLoginResult>> Handle(
        ExternalLoginCommand command,
        CancellationToken cancellationToken
    )
    {
        if (command.Mode == ExternalLoginMode.Link)
        {
            return await LinkAsync(command, cancellationToken);
        }

        var user = await userManager.FindByLoginAsync(command.Provider, command.ProviderKey);
        if (user is not null)
        {
            var audit = Audit(user.Email ?? command.Email ?? string.Empty, null);
            if (await userManager.IsLockedOutAsync(user))
            {
                await loginAuditor.RecordFailureAsync(user.Id, user.Email!, audit, LoginMethods.Google, LoginFailureReasons.LockedOut, cancellationToken);
                return IdentityErrors.LockedOut;
            }

            if (user.TwoFactorEnabled)
            {
                // A provider login is still only step 1 for a 2FA account: issue a challenge and let the
                // browser complete it on the same second-factor screen as a password sign-in.
                var challenge = await TwoFactorChallengeFactory.CreateAsync(
                    twoFactorChallenges,
                    passkeyCredentials,
                    user.Id,
                    cancellationToken
                );

                await loginAuditor.RecordFailureAsync(user.Id, user.Email!, audit, LoginMethods.Google, LoginFailureReasons.TwoFactorFailed, cancellationToken);
                await security.PublishAsync(
                    user.Id,
                    SecurityActions.LoginTwoFactorRequired,
                    user.Email,
                    new Dictionary<string, string> { ["provider"] = command.Provider },
                    cancellationToken
                );

                return new ExternalLoginResult(null, user.Id, false, challenge);
            }

            await userManager.ResetAccessFailedCountAsync(user);

            var (session, refreshToken) = await sessions.Create(user, cancellationToken: cancellationToken);
            await loginAuditor.RecordSuccessAsync(user, audit with { SessionId = refreshToken.SessionId }, LoginMethods.Google, cancellationToken);
            await refreshTokens.SaveChangesAsync(cancellationToken);
            await security.PublishAsync(
                user.Id,
                SecurityActions.ExternalLoginSucceeded,
                user.Email,
                new Dictionary<string, string> { ["provider"] = command.Provider },
                cancellationToken
            );

            return new ExternalLoginResult(session, user.Id, false);
        }

        var email = command.Email?.Trim();

        // Without a provider-verified email we cannot safely create the account; never link by email.
        if (string.IsNullOrWhiteSpace(email) || !command.EmailVerified)
        {
            return IdentityErrors.ExternalEmailNotVerified;
        }

        if (await userManager.FindByEmailAsync(email) is not null)
        {
            return IdentityErrors.ExternalAccountNotLinked;
        }

        var now = timeProvider.GetUtcNow();
        var created = User.CreateExternal(email, SafeDisplayName(command.DisplayName, email), now);
        var createResult = await userManager.CreateAsync(created);
        if (!createResult.Succeeded)
        {
            // A concurrent registration may have taken the email between the check and the insert.
            return IdentityErrors.ExternalAccountNotLinked;
        }

        var addLogin = await userManager.AddLoginAsync(
            created,
            new UserLoginInfo(command.Provider, command.ProviderKey, command.Provider)
        );
        if (!addLogin.Succeeded)
        {
            await userManager.DeleteAsync(created);
            return IdentityErrors.ExternalLoginFailed;
        }

        await eventBus.PublishAsync(
            new UserRegisteredIntegrationEvent(Guid.CreateVersion7(), now, created.Id, email),
            cancellationToken
        );

        // The provider already verified this address; Kyc needs the fact to unlock Tier 1.
        await eventBus.PublishAsync(
            new UserEmailVerifiedIntegrationEvent(Guid.CreateVersion7(), now, created.Id),
            cancellationToken
        );

        var (newSession, newRefresh) = await sessions.Create(created, cancellationToken: cancellationToken);
        await loginAuditor.RecordSuccessAsync(created, Audit(email, newRefresh.SessionId), LoginMethods.Google, cancellationToken);
        await refreshTokens.SaveChangesAsync(cancellationToken);
        await security.PublishAsync(
            created.Id,
            SecurityActions.ExternalLoginSucceeded,
            email,
            new Dictionary<string, string> { ["provider"] = command.Provider, ["created"] = "true" },
            cancellationToken
        );

        return new ExternalLoginResult(newSession, created.Id, false);
    }

    private async Task<Result<ExternalLoginResult>> LinkAsync(
        ExternalLoginCommand command,
        CancellationToken cancellationToken
    )
    {
        var userId = command.Ticket is null
            ? null
            : await tickets.ConsumeAsync(command.Ticket, command.Provider, cancellationToken);

        if (userId is null)
        {
            return IdentityErrors.InvalidLinkTicket;
        }

        var user = await userManager.FindByIdAsync(userId.Value.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        var existing = await userManager.FindByLoginAsync(command.Provider, command.ProviderKey);
        if (existing is not null)
        {
            // Linking the same account twice is a no-op; a different account is a conflict.
            return existing.Id == user.Id
                ? new ExternalLoginResult(null, user.Id, true)
                : IdentityErrors.ExternalLoginAlreadyLinked;
        }

        var added = await userManager.AddLoginAsync(
            user,
            new UserLoginInfo(command.Provider, command.ProviderKey, command.Provider)
        );
        if (!added.Succeeded)
        {
            return IdentityErrors.ExternalLoginFailed;
        }

        await security.PublishAsync(
            user.Id,
            SecurityActions.ExternalLoginLinked,
            user.Email,
            new Dictionary<string, string> { ["provider"] = command.Provider },
            cancellationToken
        );

        return new ExternalLoginResult(null, user.Id, true);
    }

    private LoginAuditContext Audit(string email, Guid? sessionId)
    {
        var ip = clientContext.IpAddress;
        var location = geoIpLocator.Locate(ip);
        return new LoginAuditContext(email, ip, clientContext.UserAgent, location?.Country, location?.City, sessionId);
    }

    /// <summary>Provider names are free text; keep them printable and inside the profile limit.</summary>
    private static string SafeDisplayName(string? displayName, string email)
    {
        var candidate = new string(
            (displayName ?? string.Empty).Where(character => !char.IsControl(character)).ToArray()
        ).Trim();

        if (candidate.Length == 0)
        {
            candidate = email.Split('@')[0];
        }

        return candidate.Length <= 64 ? candidate : candidate[..64];
    }
}
