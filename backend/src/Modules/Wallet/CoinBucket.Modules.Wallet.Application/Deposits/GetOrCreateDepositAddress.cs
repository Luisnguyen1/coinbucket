using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Wallet.Application.Abstractions;
using CoinBucket.Modules.Wallet.Domain;
using CoinBucket.Modules.Wallet.Domain.Deposits;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Wallet.Application.Deposits;

public sealed record GetOrCreateDepositAddressCommand(Guid UserId, string Network) : ICommand<DepositAddressDto>;

internal sealed class GetOrCreateDepositAddressValidator : AbstractValidator<GetOrCreateDepositAddressCommand>
{
    public GetOrCreateDepositAddressValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.Network)
            .NotEmpty()
            .Matches("^[A-Za-z0-9]{2,16}$")
            .WithMessage("Network codes are 2-16 letters/digits.");
    }
}

/// <summary>
/// Returns the user's deposit address on a network, generating (and persisting) it on first call
/// (CUS-003). The address comes from <see cref="ICustodyProvider"/> — never derived in the application
/// database, and no private keys are ever stored.
/// </summary>
internal sealed class GetOrCreateDepositAddressHandler(
    IWalletDbContext db,
    ICustodyProvider custody,
    TimeProvider timeProvider
) : ICommandHandler<GetOrCreateDepositAddressCommand, DepositAddressDto>
{
    public async Task<Result<DepositAddressDto>> Handle(
        GetOrCreateDepositAddressCommand command,
        CancellationToken cancellationToken
    )
    {
        var networkCode = Domain.Networks.Network.Normalize(command.Network);

        var network = await db
            .Networks.AsNoTracking()
            .Where(n => n.Code == networkCode && n.IsActive && n.DepositEnabled)
            .SingleOrDefaultAsync(cancellationToken);
        if (network is null)
        {
            var exists = await db.Networks.AsNoTracking().AnyAsync(n => n.Code == networkCode, cancellationToken);
            return exists ? WalletErrors.DepositsDisabled : WalletErrors.NetworkNotFound;
        }

        var existing = await db
            .DepositAddresses.AsNoTracking()
            .Where(a => a.UserId == command.UserId && a.NetworkCode == networkCode)
            .SingleOrDefaultAsync(cancellationToken);
        if (existing is not null)
        {
            return ToDto(existing);
        }

        var generated = await custody.GenerateAddressAsync(command.UserId, networkCode, cancellationToken);
        var address = DepositAddress.Create(
            Guid.CreateVersion7(),
            command.UserId,
            networkCode,
            generated.Address,
            generated.Memo,
            timeProvider.GetUtcNow()
        );

        db.DepositAddresses.Add(address);
        await db.SaveChangesAsync(cancellationToken);

        return ToDto(address);
    }

    private static DepositAddressDto ToDto(DepositAddress address) =>
        new(address.NetworkCode, address.Address, address.Memo);
}
