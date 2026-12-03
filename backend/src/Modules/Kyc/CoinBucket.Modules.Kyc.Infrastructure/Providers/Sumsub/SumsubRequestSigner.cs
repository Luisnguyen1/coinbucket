using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Kyc.Infrastructure.Providers.Sumsub;

/// <summary>
/// DelegatingHandler that signs outbound Sumsub requests with HMAC-SHA256.
/// Adds: X-App-Token, X-App-Access-Ts (unix seconds), X-App-Access-Sig = hex(HMAC-SHA256(secret, ts + METHOD + pathAndQuery + body)).
/// </summary>
internal sealed class SumsubRequestSigner : DelegatingHandler
{
    private readonly SumsubOptions _options;

    public SumsubRequestSigner(IOptions<SumsubOptions> options)
    {
        _options = options.Value;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var method = request.Method.Method.ToUpperInvariant();
        var pathAndQuery = request.RequestUri!.PathAndQuery;
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);

        var payload = $"{timestamp}{method}{pathAndQuery}{body}";
        var signature = ComputeSignature(_options.SecretKey, payload);

        request.Headers.Add("X-App-Token", _options.AppToken);
        request.Headers.Add("X-App-Access-Ts", timestamp);
        request.Headers.Add("X-App-Access-Sig", signature);

        return await base.SendAsync(request, cancellationToken);
    }

    private static string ComputeSignature(string secret, string payload)
    {
        var keyBytes = Encoding.UTF8.GetBytes(secret);
        var payloadBytes = Encoding.UTF8.GetBytes(payload);
        var hash = HMACSHA256.HashData(keyBytes, payloadBytes);
        return Convert.ToHexStringLower(hash);
    }
}

/// <summary>Configuration for the Sumsub HTTP client (bound from Kyc:Sumsub).</summary>
public sealed class SumsubOptions
{
    public string BaseUrl { get; init; } = "https://api.sumsub.com";
    public string AppToken { get; init; } = string.Empty;
    public string SecretKey { get; init; } = string.Empty;
    public string WebhookSecretKey { get; init; } = string.Empty;
    public int AccessTokenTtlSeconds { get; init; } = 600;
    public SumsubLevels Levels { get; init; } = new();
    public bool AllowSha1Webhooks { get; init; } = false;
}

public sealed class SumsubLevels
{
    public string Tier1 { get; init; } = "basic-kyc-level";
    public string Tier2 { get; init; } = "advanced-kyc-level";
}
