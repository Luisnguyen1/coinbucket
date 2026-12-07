using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Application.Webhooks;
using CoinBucket.Modules.Kyc.Domain;
using CoinBucket.Modules.Kyc.Infrastructure.Providers.Sumsub;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Kyc.Infrastructure.Endpoints;

/// <summary>Sumsub webhook receiver (KYC-002-BE2): verifies HMAC signature over raw body and parses event.</summary>
internal sealed class SumsubWebhookEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("api/kyc/webhooks/sumsub", HandleAsync)
            .WithName("SumsubWebhook")
            .WithTags(Tags.Kyc)
            .AllowAnonymous()
            .ExcludeFromDescription()
            .DisableAntiforgery()
            .Produces(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge);

    private static async Task<IResult> HandleAsync(
        HttpContext http,
        [Microsoft.AspNetCore.Mvc.FromServices] IOptions<KycOptions> options,
        [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<ProcessKycWebhookCommand> handler,
        CancellationToken cancellationToken
    )
    {
        var sumsub = options.Value.Sumsub;
        if (string.IsNullOrEmpty(sumsub.WebhookSecretKey))
        {
            return KycErrors.WebhookNotConfigured.ToProblem();
        }

        // Read raw body with size limit
        http.Request.EnableBuffering();
        var bodyBytes = new byte[256 * 1024];
        var totalRead = 0;
        var buffer = new byte[4096];
        int read;
        while ((read = await http.Request.Body.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (totalRead + read > bodyBytes.Length)
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status413PayloadTooLarge,
                    title: "Request body too large",
                    extensions: new Dictionary<string, object?> { ["code"] = "Kyc.PayloadTooLarge" }
                );
            }
            buffer.AsSpan(0, read).CopyTo(bodyBytes.AsSpan(totalRead));
            totalRead += read;
        }
        var rawBody = bodyBytes.AsSpan(0, totalRead);

        // Build headers dictionary for signature verification
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in http.Request.Headers)
        {
            headers[key] = value.ToString();
        }

        // Use SumsubKycProvider.ParseWebhook to verify signature and parse
        var provider = http.RequestServices.GetRequiredService<SumsubKycProvider>();
        var parseResult = provider.ParseWebhook(rawBody, headers);
        if (parseResult.IsFailure)
        {
            return parseResult.Error.ToProblem();
        }

        // Process the webhook event
        var result = await handler.Handle(new ProcessKycWebhookCommand(parseResult.Value), cancellationToken);
        return result.Match(() => Results.Ok());
    }
}
