using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using InfraSumsubOptions = CoinBucket.Modules.Kyc.Infrastructure.SumsubOptions;

namespace CoinBucket.Modules.Kyc.Infrastructure.Providers.Sumsub;

/// <summary>
/// DelegatingHandler that signs outbound Sumsub requests with HMAC-SHA256.
/// Adds: X-App-Token, X-App-Access-Ts (unix seconds), X-App-Access-Sig = hex(HMAC-SHA256(secret, ts + METHOD + pathAndQuery + body)).
/// </summary>
internal sealed class SumsubRequestSigner : DelegatingHandler
{
    private readonly InfraSumsubOptions _options;

    public SumsubRequestSigner(IOptions<InfraSumsubOptions> options)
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
