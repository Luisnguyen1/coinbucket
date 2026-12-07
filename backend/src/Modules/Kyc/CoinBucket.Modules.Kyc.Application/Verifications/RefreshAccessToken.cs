using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Domain;
using CoinBucket.Modules.Kyc.Domain.Verifications;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Kyc.Application.Verifications;

/// <summary>Fresh SDK token for the caller's active verification (KYC-002).</summary>
public sealed record AccessTokenDto(string AccessToken, DateTimeOffset AccessTokenExpiresAt);

public sealed record RefreshAccessTokenCommand(Guid UserId) : ICommand<AccessTokenDto>;

internal sealed class RefreshAccessTokenValidator : AbstractValidator<RefreshAccessTokenCommand>
{
    public RefreshAccessTokenValidator() => RuleFor(c => c.UserId).NotEmpty();
}

internal sealed class RefreshAccessTokenHandler(IKycDbContext db, IKycProvider provider)
    : ICommandHandler<RefreshAccessTokenCommand, AccessTokenDto>
{
    public async Task<Result<AccessTokenDto>> Handle(
        RefreshAccessTokenCommand command,
        CancellationToken cancellationToken
    )
    {
        var verification = await db
            .Verifications.Where(v =>
                v.UserId == command.UserId
                && (
                    v.Status == VerificationStatus.Initiated
                    || v.Status == VerificationStatus.Pending
                    || v.Status == VerificationStatus.InReview
                    || v.Status == VerificationStatus.ResubmissionRequested
                )
            )
            .OrderByDescending(v => v.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (verification is null)
        {
            return KycErrors.VerificationNotFound;
        }

        var token = await provider.CreateAccessTokenAsync(
            command.UserId,
            verification.ProviderLevelName,
            cancellationToken
        );

        return token.IsFailure
            ? token.Error
            : new AccessTokenDto(token.Value.Token, token.Value.ExpiresAt);
    }
}
