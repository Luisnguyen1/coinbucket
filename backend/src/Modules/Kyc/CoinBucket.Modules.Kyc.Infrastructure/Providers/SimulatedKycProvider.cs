using System.Collections.Concurrent;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Domain.Applicants;

namespace CoinBucket.Modules.Kyc.Infrastructure.Providers;

/// <summary>
/// Fully offline KYC provider (KYC-002). Applicant creation returns a local "sim-" reference instantly;
/// outcomes are set at runtime through <c>POST /api/kyc/simulate/decision</c> (gated to the simulated
/// provider) which then runs the real webhook processing path. The state is intentionally in-memory:
/// it exists to exercise the flow locally and in integration tests, never in production.
/// </summary>
public sealed class SimulatedKycProvider : IKycProvider
{
    private readonly ConcurrentDictionary<string, KycProviderResult> _outcomes = new();

    public string Name => "simulated";

    public Task<string> CreateApplicantAsync(Guid userId, Tier tier, CancellationToken cancellationToken) =>
        Task.FromResult($"sim-{userId:N}-t{(int)tier}");

    public Task<KycProviderResult> GetApplicantStatusAsync(
        string providerReference,
        CancellationToken cancellationToken
    ) =>
        Task.FromResult(
            _outcomes.TryGetValue(providerReference, out var outcome)
                ? outcome
                : new KycProviderResult(KycProviderOutcome.Init, null)
        );

    /// <summary>Sets the outcome a future webhook (or the simulate endpoint) will deliver.</summary>
    public void SetOutcome(string providerReference, KycProviderOutcome outcome, string? reason) =>
        _outcomes[providerReference] = new KycProviderResult(outcome, reason);
}
