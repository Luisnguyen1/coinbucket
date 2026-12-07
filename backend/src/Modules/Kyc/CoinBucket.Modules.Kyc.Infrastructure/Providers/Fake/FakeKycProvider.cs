using System.Collections.Concurrent;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Application.Webhooks;

namespace CoinBucket.Modules.Kyc.Infrastructure.Providers.Fake;

/// <summary>Fake KYC provider for Development and integration tests (KYC-002). Returns deterministic
/// applicant ids and tokens; outcomes are controlled by the simulate-review dev endpoint.</summary>
public sealed class FakeKycProvider : IKycProvider
{
    private readonly ConcurrentDictionary<string, (string LevelName, ProviderApplicantReview Review)> _applicants = new();
    private readonly ConcurrentDictionary<string, ProviderAccessToken> _tokens = new();

    public string Name => "fake";

    public Task<Result<ProviderApplicant>> CreateApplicantAsync(
        Guid userId,
        string levelName,
        CancellationToken cancellationToken
    )
    {
        var id = $"fake-{userId:N}-{levelName}";
        _applicants.TryAdd(id, (levelName, new ProviderApplicantReview(ProviderReviewStatus.Init, null, null, [], null, null)));
        return Task.FromResult(Result.Success(new ProviderApplicant(id, levelName)));
    }

    public Task<Result<ProviderAccessToken>> CreateAccessTokenAsync(
        Guid userId,
        string levelName,
        CancellationToken cancellationToken
    )
    {
        var token = $"fake-token-{Guid.CreateVersion7():N}";
        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(10);
        _tokens[token] = new ProviderAccessToken(token, expiresAt);
        return Task.FromResult(Result.Success(new ProviderAccessToken(token, expiresAt)));
    }

    public Task<Result<ProviderApplicantReview>> GetApplicantReviewAsync(
        string providerApplicantId,
        CancellationToken cancellationToken
    )
    {
        if (_applicants.TryGetValue(providerApplicantId, out var data))
        {
            return Task.FromResult(Result.Success(data.Review));
        }
        return Task.FromResult(Result.Failure<ProviderApplicantReview>(
            Error.NotFound("Kyc.ProviderApplicantNotFound", "Fake applicant not found")));
    }

    public Result<KycWebhookEvent> ParseWebhook(
        ReadOnlySpan<byte> rawBody,
        IReadOnlyDictionary<string, string> headers
    )
    {
        // Fake provider doesn't enforce signatures in dev; accept any payload.
        var payload = System.Text.Json.JsonSerializer.Deserialize<FakeWebhookPayload>(
            rawBody,
            new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true }
        );

        if (payload is null)
        {
            return Error.Failure("Kyc.WebhookPayloadInvalid", "Invalid webhook JSON payload");
        }

        var eventKey = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(rawBody));

        return new KycWebhookEvent(
            EventKey: eventKey,
            Provider: "fake",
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

    /// <summary>Sets the review outcome for a fake applicant (called by dev simulate endpoint).</summary>
    public void SetReview(string providerApplicantId, ProviderApplicantReview review)
    {
        if (_applicants.TryGetValue(providerApplicantId, out var existing))
        {
            _applicants[providerApplicantId] = (existing.LevelName, review);
        }
    }

    private sealed record FakeWebhookPayload(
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
