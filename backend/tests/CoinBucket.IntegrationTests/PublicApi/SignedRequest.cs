using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using CoinBucket.BuildingBlocks.Infrastructure.Authentication;

namespace CoinBucket.IntegrationTests.PublicApi;

public static class SignedRequest
{
    public static Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string pathAndQuery,
        string keyId,
        string secret,
        string? jsonBody = null,
        long? timestampOverride = null,
        int? recvWindow = null,
        string? signatureOverride = null
    )
    {
        var timestamp = timestampOverride ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var body = jsonBody ?? string.Empty;
        var canonical = $"{timestamp}{method.Method.ToUpperInvariant()}{pathAndQuery}{body}";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var signature = signatureOverride ?? Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();

        var request = new HttpRequestMessage(method, pathAndQuery);
        if (jsonBody is not null)
        {
            request.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
        }

        request.Headers.Add(ApiKeyDefaults.ApiKeyHeader, keyId);
        request.Headers.Add(ApiKeyDefaults.TimestampHeader, timestamp.ToString(System.Globalization.CultureInfo.InvariantCulture));
        request.Headers.Add(ApiKeyDefaults.SignatureHeader, signature);
        if (recvWindow.HasValue)
        {
            request.Headers.Add(ApiKeyDefaults.RecvWindowHeader, recvWindow.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        return client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
