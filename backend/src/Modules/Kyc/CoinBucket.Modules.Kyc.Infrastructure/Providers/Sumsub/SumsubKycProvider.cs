using System.Globalization;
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
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };

    private readonly HttpClient _http;
    private readonly InfraSumsubOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SumsubKycProvider> _logger;

    public SumsubKycProvider(
        HttpClient http,
        IOptions<InfraSumsubOptions> options,
        TimeProvider timeProvider,
        ILogger<SumsubKycProvider> logger
    )
    {
        _http = http;
        _options = options.Value;
        _timeProvider = timeProvider;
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
            return result is null ? KycErrors.ProviderUnavailable : new ProviderApplicant(result.Id, levelName);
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
                : new ProviderAccessToken(
                    result.Token,
                    _timeProvider.GetUtcNow().AddSeconds(_options.AccessTokenTtlSeconds)
                );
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

            var review = await response.Content.ReadFromJsonAsync<SumsubApplicantReviewResponse>(
                JsonOptions,
                cancellationToken
            );
            if (review is null)
            {
                return KycErrors.ProviderUnavailable;
            }

            var reviewResult = review.ReviewResult;

            var reviewAnswer = reviewResult?.ReviewAnswer switch
            {
                SumsubReviewAnswer.Green => "GREEN",
                SumsubReviewAnswer.Red => "RED",
                _ => null,
            };

            var rejectType = reviewResult?.ReviewRejectType switch
            {
                SumsubRejectType.Final => "FINAL",
                SumsubRejectType.Retry => "RETRY",
                _ => null,
            };

            DateTimeOffset? documentValidUntil = ParseDocumentValidUntil(review.Info);

            var reviewStatus = reviewResult?.ReviewStatus?.Trim().ToLowerInvariant() switch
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
                reviewResult?.RejectLabels ?? [],
                reviewResult?.ClientComment,
                documentValidUntil
            );
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            LogProviderException(_logger, "get-review", ex.Message);
            return KycErrors.ProviderUnavailable;
        }
    }

    public Result<KycWebhookEvent> ParseWebhook(ReadOnlySpan<byte> rawBody, IReadOnlyDictionary<string, string> headers)
    {
        var digestAlg = headers.TryGetValue("X-Payload-Digest-Alg", out var alg) ? alg : "HMAC_SHA256_HEX";
        var providedDigest = headers.TryGetValue("X-Payload-Digest", out var digest) ? digest : null;

        if (string.IsNullOrWhiteSpace(providedDigest))
        {
            return KycErrors.InvalidWebhookSignature;
        }

        var digestOk =
            digestAlg.Equals("HMAC_SHA256_HEX", StringComparison.OrdinalIgnoreCase)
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
        var createdAt = ParseCreatedAt(payload.CreatedAtMs, payload.CreatedAt);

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
            CreatedAt: createdAt
        );
    }

    private static DateTimeOffset ParseCreatedAt(System.Text.Json.JsonElement? createdAtMs, string? createdAt)
    {
        if (createdAtMs is { } value)
        {
            if (value.ValueKind == System.Text.Json.JsonValueKind.Number && value.TryGetInt64(out var ms))
            {
                return DateTimeOffset.FromUnixTimeMilliseconds(ms);
            }

            if (value.ValueKind == System.Text.Json.JsonValueKind.String)
            {
                var text = value.GetString();
                if (long.TryParse(text, out var msFromString))
                {
                    return DateTimeOffset.FromUnixTimeMilliseconds(msFromString);
                }

                if (DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsedMs))
                {
                    return parsedMs;
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(createdAt)
            && DateTimeOffset.TryParse(createdAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsedCreatedAt))
        {
            return parsedCreatedAt;
        }

        return DateTimeOffset.UtcNow;
    }

    private static DateTimeOffset? ParseDocumentValidUntil(SumsubApplicantInfo? info)
    {
        var dates = (info?.IdDocs ?? [])
            .Select(doc => doc.ValidUntil)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value =>
                DateTimeOffset.TryParse(
                    value,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var parsed
                )
                    ? parsed
                    : (DateTimeOffset?)null
            )
            .Where(parsed => parsed is not null)
            .Select(parsed => parsed!.Value)
            .ToList();

        return dates.Count == 0 ? null : dates.Max();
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
