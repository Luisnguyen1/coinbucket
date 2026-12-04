namespace CoinBucket.Modules.Kyc.Infrastructure.Providers.Sumsub;

/// <summary>Sumsub applicant creation response.</summary>
public sealed record SumsubApplicantResponse(string Id, string CreatedAtMs);

/// <summary>Sumsub SDK access token response. Sumsub returns only the token, so expiry comes from the configured TTL.</summary>
public sealed record SumsubAccessTokenResponse(string Token);

/// <summary>Sumsub applicant review details (one endpoint for KYC-002/005).</summary>
public sealed record SumsubApplicantReviewResponse(
    string Id,
    string ExternalUserId,
    string LevelName,
    SumsubReviewResult? ReviewResult,
    string CreatedAtMs,
    SumsubApplicantInfo? Info = null
);

/// <summary>Applicant profile data returned alongside a review.</summary>
public sealed record SumsubApplicantInfo(IReadOnlyList<SumsubIdDoc>? IdDocs = null);

/// <summary>Identity document metadata; only the expiry date is persisted, never the document itself.</summary>
public sealed record SumsubIdDoc(string? IdDocType = null, string? ValidUntil = null);

/// <summary>Review result from Sumsub's applicant/one endpoint.</summary>
public sealed record SumsubReviewResult(
    string ReviewStatus,
    SumsubReviewAnswer? ReviewAnswer,
    SumsubRejectType? ReviewRejectType,
    IReadOnlyList<string>? RejectLabels,
    string? ClientComment
);

/// <summary>GREEN = approved, RED = rejected.</summary>
public enum SumsubReviewAnswer
{
    Green,
    Red,
}

/// <summary>FINAL = permanent decision, RETRY = user can resubmit.</summary>
public enum SumsubRejectType
{
    Final,
    Retry,
}

/// <summary>Sumsub webhook payload (minimal fields we care about).</summary>
public sealed record SumsubWebhookPayload(
    string Type,
    string ApplicantId,
    string ExternalUserId,
    string LevelName,
    SumsubReviewResult? ReviewResult,
    string? CorrelationId,
    System.Text.Json.JsonElement? CreatedAtMs = null,
    string? CreatedAt = null
);
