using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Application.Webhooks;

namespace CoinBucket.Modules.Kyc.Infrastructure.Providers;

/// <summary>
/// Offline KYC provider for dev/test (KYC-002). Applicant creation returns a local "sim-" reference;
/// outcomes are set through <c>POST /api/kyc/simulate/decision</c> which then runs the real webhook path.
/// </summary>
public sealed class SimulatedKycProvider : IKycProvider
{
    private readonly ConcurrentDictionary<string, ProviderApplicantReview> _reviews = new();

    public string Name => "simulated";

    public Task<Result<ProviderApplicant>> CreateApplicantAsync(
        Guid userId,
        string levelName,
        CancellationToken cancellationToken
    )
    {
        var id = $"sim-{userId:N}-{levelName}";
        _reviews.TryAdd(id, new ProviderApplicantReview(ProviderReviewStatus.Init, null, null, [], null, null));
        return Task.FromResult(Result.Success(new ProviderApplicant(id, levelName)));
    }

    public Task<Result<ProviderAccessToken>> CreateAccessTokenAsync(
        Guid userId,
        string levelName,
        CancellationToken cancellationToken
    )
    {
        var token = $"sim-token-{Guid.CreateVersion7():N}";
        return Task.FromResult(
            Result.Success(new ProviderAccessToken(token, DateTimeOffset.UtcNow.AddMinutes(10)))
        );
    }

    public Task<Result<ProviderApplicantReview>> GetApplicantReviewAsync(
        string providerApplicantId,
        CancellationToken cancellationToken
    )
    {
        if (_reviews.TryGetValue(providerApplicantId, out var review))
        {
            return Task.FromResult(Result.Success(review));
        }

        return Task.FromResult(
            Result.Failure<ProviderApplicantReview>(
                Error.NotFound("Kyc.ProviderApplicantNotFound", "Simulated applicant not found")
            )
        );
    }

    public Result<KycWebhookEvent> ParseWebhook(
        ReadOnlySpan<byte> rawBody,
        IReadOnlyDictionary<string, string> headers
    )
    {
        var payload = JsonSerializer.Deserialize<SimulatedWebhookPayload>(
            rawBody,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
        );

        if (payload is null)
        {
            return Error.Failure("Kyc.WebhookPayloadInvalid", "Invalid webhook JSON payload");
        }

        var eventKey = Convert.ToHexStringLower(SHA256.HashData(rawBody));

        return new KycWebhookEvent(
            EventKey: eventKey,
            Provider: "simulated",
            EventType: payload.Type,
            ProviderApplicantId: payload.ApplicantId,
            ExternalUserId: payload.ExternalUserId,
            LevelName: payload.LevelName,
            ReviewAnswer: payload.ReviewAnswer,
            RejectType: payload.RejectType,
            RejectLabels: payload.RejectLabels ?? [],
            ClientComment: payload.ClientComment,
            CorrelationId: payload.CorrelationId,
            CreatedAt: payload.CreatedAt
        );
    }

    /// <summary>Sets the outcome a future webhook (or the simulate endpoint) will deliver.</summary>
    public void SetOutcome(string providerReference, KycProviderOutcome outcome, string? reason)
    {
        var (answer, rejectType) = outcome switch
        {
            KycProviderOutcome.Approved => ("GREEN", (string?)null),
            KycProviderOutcome.Rejected => ("RED", "FINAL"),
            KycProviderOutcome.ReviewNeeded => (null, null),
            _ => (null, null),
        };

        var review = new ProviderApplicantReview(
            outcome == KycProviderOutcome.Init ? ProviderReviewStatus.Init : ProviderReviewStatus.Completed,
            answer,
            rejectType,
            [],
            reason,
            null
        );

        _reviews.AddOrUpdate(providerReference, review, (_, _) => review);
    }

    private sealed record SimulatedWebhookPayload(
        string Type,
        string ApplicantId,
        string ExternalUserId,
        string LevelName,
        string? ReviewAnswer,
        string? RejectType,
        IReadOnlyList<string>? RejectLabels,
        string? ClientComment,
        string? CorrelationId,
        DateTimeOffset CreatedAt
    );
}
