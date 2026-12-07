namespace CoinBucket.Modules.Kyc.Application.Reviews;

/// <summary>
/// Manual-review settings (KYC-004). Bound from <c>Kyc:Sumsub</c> / <c>Kyc:Review</c> by Infrastructure so
/// the Application layer never reads configuration directly.
/// </summary>
public sealed class KycReviewOptions
{
    /// <summary>How long a claim blocks other reviewers before it can be taken over.</summary>
    public TimeSpan ClaimWindow { get; init; } = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Sumsub cockpit deep link template; <c>{0}</c> is the provider applicant id. Reviewers open the
    /// documents at the provider, never through CoinBucket.
    /// </summary>
    public string DashboardApplicantUrlTemplate { get; init; } =
        "https://cockpit.sumsub.com/checkus#/applicant/{0}/basicInfo";
}
