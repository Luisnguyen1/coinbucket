using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Application.Webhooks;
using CoinBucket.Modules.Kyc.Domain;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using InfraSumsubOptions = CoinBucket.Modules.Kyc.Infrastructure.SumsubOptions;

namespace CoinBucket.Modules.Kyc.Infrastructure.Providers.Sumsub;

/// <summary>Sumsub KYC provider (KYC-002). Calls Sumsub REST API with HMAC-SHA256 request signing.</summary>
public sealed partial class SumsubKycProvider : IKycProvider
{
    private readonly HttpClient _http;
    private readonly InfraSumsubOptions _options;
    private readonly ILogger<SumsubKycProvider> _logger;

    public SumsubKycProvider(HttpClient http, IOptions<InfraSumsubOptions> options, ILogger<SumsubKycProvider> logger)
    {
        _http = http;
        _options = options.Value;
        _logger = logger;
    }

    public string Name => "sumsub";

    public async Task<Result<ProviderApplicant>> CreateApplicantAsync(
        Guid userId,
        string levelName,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var body = new { externalUserId = userId.ToString("N") };
            var response = await _http.PostAsJsonAsync(
                $"resources/applicants?levelName={Uri.EscapeDataString(levelName)}",
                body,
                cancellationToken
            );

            if (!response.IsSuccessStatusCode)
            {
                LogProviderFailure(_logger, "create-applicant", (int)response.StatusCode);
                return KycErrors.ProviderUnavailable;
            }

            var result = await response.Content.ReadFromJsonAsync<SumsubApplicantResponse>(cancellationToken);
            return result is null
                ? KycErrors.ProviderUnavailable
                : new ProviderApplicant(result.Id, levelName);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            LogProviderException(_logger, "create-applicant", ex.Message);
            return KycErrors.ProviderUnavailable;
        }
    }

    public async Task<Result<ProviderAccessToken>> CreateAccessTokenAsync(
        Guid userId,
        string levelName,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var body = new
            {
                userId = userId.ToString("N"),
                levelName,
                ttlInSecs = _options.AccessTokenTtlSeconds,
            };

            var response = await _http.PostAsJsonAsync("resources/accessTokens/sdk", body, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                LogProviderFailure(_logger, "create-access-token", (int)response.StatusCode);
                return KycErrors.ProviderUnavailable;
            }

            var result = await response.Content.ReadFromJsonAsync<SumsubAccessTokenResponse>(cancellationToken);
            return result is null
                ? KycErrors.ProviderUnavailable
                : new ProviderAccessToken(result.Token, DateTimeOffset.FromUnixTimeMilliseconds(result.ExpiresAtMs));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            LogProviderException(_logger, "create-access-token", ex.Message);
            return KycErrors.ProviderUnavailable;
        }
    }

    public async Task<Result<ProviderApplicantReview>> GetApplicantReviewAsync(
        string providerApplicantId,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var response = await _http.GetAsync($"resources/applicants/{providerApplicantId}/one", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                LogProviderFailure(_logger, "get-review", (int)response.StatusCode);
                return KycErrors.ProviderUnavailable;
            }

            var review = await response.Content.ReadFromJsonAsync<SumsubApplicantReviewResponse>(cancellationToken);
            if (review is null)
            {
                return KycErrors.ProviderUnavailable;
            }

            var reviewAnswer = review.ReviewResult.ReviewAnswer switch
            {
                SumsubReviewAnswer.Green => "GREEN",
                SumsubReviewAnswer.Red => "RED",
                _ => null,
            };

            var rejectType = review.ReviewResult.ReviewRejectType switch
            {
                SumsubRejectType.Final => "FINAL",
                SumsubRejectType.Retry => "RETRY",
                _ => null,
            };

            DateTimeOffset? documentValidUntil = long.TryParse(review.CreatedAtMs, out var ms)
                ? DateTimeOffset.FromUnixTimeMilliseconds(ms)
                : (DateTimeOffset?)null;

            var reviewStatus = review.ReviewResult.ReviewStatus?.Trim().ToLowerInvariant() switch
            {
                "init" => ProviderReviewStatus.Init,
                "pending" => ProviderReviewStatus.Pending,
                "prechecked" => ProviderReviewStatus.Prechecked,
                "queued" => ProviderReviewStatus.Queued,
                "completed" => ProviderReviewStatus.Completed,
                _ => ProviderReviewStatus.Unknown,
            };

            return new ProviderApplicantReview(
                reviewStatus,
                reviewAnswer,
                rejectType,
                review.ReviewResult.RejectLabels ?? [],
                review.ReviewResult.ClientComment,
                documentValidUntil
            );
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            LogProviderException(_logger, "get-review", ex.Message);
            return KycErrors.ProviderUnavailable;
        }
    }

    public Result<KycWebhookEvent> ParseWebhook(
        ReadOnlySpan<byte> rawBody,
        IReadOnlyDictionary<string, string> headers
    )
    {
        var digestAlg = headers.TryGetValue("X-Payload-Digest-Alg", out var alg) ? alg : "HMAC_SHA256_HEX";
        var providedDigest = headers.TryGetValue("X-Payload-Digest", out var digest) ? digest : null;

        if (string.IsNullOrWhiteSpace(providedDigest))
        {
            return KycErrors.InvalidWebhookSignature;
        }

        var digestOk = digestAlg.Equals("HMAC_SHA256_HEX", StringComparison.OrdinalIgnoreCase)
            ? FixedTimeEqualsHex(ComputeHmacSha256(_options.WebhookSecretKey, rawBody), providedDigest)
            : digestAlg.Equals("HMAC_SHA512_HEX", StringComparison.OrdinalIgnoreCase)
                ? FixedTimeEqualsHex(ComputeHmacSha512(_options.WebhookSecretKey, rawBody), providedDigest)
                : digestAlg.Equals("HMAC_SHA1_HEX", StringComparison.OrdinalIgnoreCase) && _options.AllowSha1Webhooks
                    ? FixedTimeEqualsHex(ComputeHmacSha1(_options.WebhookSecretKey, rawBody), providedDigest)
                    : false;

        if (!digestOk)
        {
            LogInvalidWebhookSignature(_logger, digestAlg);
            return KycErrors.InvalidWebhookSignature;
        }

        SumsubWebhookPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<SumsubWebhookPayload>(
                rawBody,
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                    Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
                }
            );
        }
        catch (JsonException)
        {
            return KycErrors.WebhookPayloadInvalid;
        }

        if (payload is null)
        {
            return KycErrors.WebhookPayloadInvalid;
        }

        var reviewAnswer = payload.ReviewResult?.ReviewAnswer switch
        {
            SumsubReviewAnswer.Green => "GREEN",
            SumsubReviewAnswer.Red => "RED",
            _ => null,
        };

        var rejectType = payload.ReviewResult?.ReviewRejectType switch
        {
            SumsubRejectType.Final => "FINAL",
            SumsubRejectType.Retry => "RETRY",
            _ => null,
        };

        var eventKey = Convert.ToHexStringLower(SHA256.HashData(rawBody));

        return new KycWebhookEvent(
            EventKey: eventKey,
            Provider: "sumsub",
            EventType: payload.Type,
            ProviderApplicantId: payload.ApplicantId,
            ExternalUserId: payload.ExternalUserId,
            LevelName: payload.LevelName,
            ReviewAnswer: reviewAnswer,
            RejectType: rejectType,
            RejectLabels: payload.ReviewResult?.RejectLabels ?? [],
            ClientComment: payload.ReviewResult?.ClientComment,
            CorrelationId: payload.CorrelationId,
            CreatedAt: DateTimeOffset.FromUnixTimeMilliseconds(payload.CreatedAtMs)
        );
    }

    private static bool FixedTimeEqualsHex(string expectedHex, string providedHex)
    {
        var provided = providedHex.Trim();
        if (provided.Length != expectedHex.Length || !provided.All(Uri.IsHexDigit))
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(expectedHex.ToUpperInvariant()),
            Encoding.ASCII.GetBytes(provided.ToUpperInvariant())
        );
    }

    private static string ComputeHmacSha256(string secret, ReadOnlySpan<byte> data) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), data));

    private static string ComputeHmacSha512(string secret, ReadOnlySpan<byte> data) =>
        Convert.ToHexStringLower(HMACSHA512.HashData(Encoding.UTF8.GetBytes(secret), data));

    private static string ComputeHmacSha1(string secret, ReadOnlySpan<byte> data) =>
        Convert.ToHexStringLower(HMACSHA1.HashData(Encoding.UTF8.GetBytes(secret), data));

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sumsub {Operation} failed with HTTP {StatusCode}")]
    private static partial void LogProviderFailure(ILogger logger, string operation, int statusCode);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sumsub {Operation} failed: {Reason}")]
    private static partial void LogProviderException(ILogger logger, string operation, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sumsub webhook signature invalid (alg {Algorithm})")]
    private static partial void LogInvalidWebhookSignature(ILogger logger, string algorithm);
}
