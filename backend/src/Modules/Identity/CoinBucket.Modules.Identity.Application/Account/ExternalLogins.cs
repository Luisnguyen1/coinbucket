using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Security;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Account;

public sealed record ExternalLoginDto(string Provider, string DisplayName);

public sealed record ExternalLinkTicketDto(string Ticket, DateTimeOffset ExpiresAt);

public sealed record GetExternalLoginsQuery(Guid UserId) : IQuery<IReadOnlyList<ExternalLoginDto>>;

internal sealed class GetExternalLoginsHandler(UserManager<User> userManager)
    : IQueryHandler<GetExternalLoginsQuery, IReadOnlyList<ExternalLoginDto>>
{
    public async Task<Result<IReadOnlyList<ExternalLoginDto>>> Handle(
        GetExternalLoginsQuery query,
        CancellationToken cancellationToken
    )
    {
        var user = await userManager.FindByIdAsync(query.UserId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        var logins = await userManager.GetLoginsAsync(user);
        IReadOnlyList<ExternalLoginDto> result = logins
            .Select(login => new ExternalLoginDto(
                login.LoginProvider,
                string.IsNullOrWhiteSpace(login.ProviderDisplayName) ? login.LoginProvider : login.ProviderDisplayName
            ))
            .ToList();

        return Result<IReadOnlyList<ExternalLoginDto>>.Success(result);
    }
}

public sealed record RemoveExternalLoginCommand(Guid UserId, string Provider) : ICommand;

internal sealed class RemoveExternalLoginValidator : AbstractValidator<RemoveExternalLoginCommand>
{
    public RemoveExternalLoginValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.Provider).NotEmpty().MaximumLength(64);
    }
}

internal sealed class RemoveExternalLoginHandler(UserManager<User> userManager, SecurityEventPublisher security)
    : ICommandHandler<RemoveExternalLoginCommand>
{
    public async Task<Result> Handle(RemoveExternalLoginCommand command, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(command.UserId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        var logins = await userManager.GetLoginsAsync(user);
        var target = logins.FirstOrDefault(login =>
            string.Equals(login.LoginProvider, command.Provider, StringComparison.OrdinalIgnoreCase)
        );

        if (target is null)
        {
            return IdentityErrors.ExternalLoginNotFound;
        }

        // A password (or another provider) must remain, otherwise the account would be unreachable.
        if (!await userManager.HasPasswordAsync(user) && logins.Count <= 1)
        {
            return IdentityErrors.CannotRemoveLastLoginMethod;
        }

        var removed = await userManager.RemoveLoginAsync(user, target.LoginProvider, target.ProviderKey);
        if (!removed.Succeeded)
        {
            return IdentityErrors.ExternalLoginNotFound;
        }

        await security.PublishAsync(
            user.Id,
            SecurityActions.ExternalLoginUnlinked,
            user.Email,
            new Dictionary<string, string> { ["provider"] = target.LoginProvider },
            cancellationToken
        );

        return Result.Success();
    }
}

/// <summary>Mints the one-time ticket a browser redirect needs to link the provider to the signed-in user.</summary>
public sealed record CreateExternalLinkTicketCommand(Guid UserId, string Provider) : ICommand<ExternalLinkTicketDto>;

internal sealed class CreateExternalLinkTicketValidator : AbstractValidator<CreateExternalLinkTicketCommand>
{
    public CreateExternalLinkTicketValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.Provider).NotEmpty().MaximumLength(64);
    }
}

internal sealed class CreateExternalLinkTicketHandler(IExternalLinkTicketStore tickets, TimeProvider timeProvider)
    : ICommandHandler<CreateExternalLinkTicketCommand, ExternalLinkTicketDto>
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(2);

    public async Task<Result<ExternalLinkTicketDto>> Handle(
        CreateExternalLinkTicketCommand command,
        CancellationToken cancellationToken
    )
    {
        var ticket = await tickets.CreateAsync(command.UserId, command.Provider, Lifetime, cancellationToken);
        return new ExternalLinkTicketDto(ticket, timeProvider.GetUtcNow().Add(Lifetime));
    }
}
