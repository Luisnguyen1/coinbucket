using System.Text.Json;
using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Application.Limits;
using CoinBucket.Modules.Kyc.Application.Profiles;
using CoinBucket.Modules.Kyc.Application.Simulate;
using CoinBucket.Modules.Kyc.Application.Status;
using CoinBucket.Modules.Kyc.Application.Webhooks;
using CoinBucket.Modules.Kyc.Contracts;
using CoinBucket.Modules.Kyc.Domain;
using CoinBucket.Modules.Kyc.Infrastructure.Providers;
using CoinBucket.Modules.Kyc.Infrastructure.Providers.Fake;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Kyc.Infrastructure.Endpoints;

internal static class Tags
{
    public const string Kyc = "Kyc";
    public const string KycAdmin = "Kyc Admin";
}

internal sealed class GetMyKycProfileEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/kyc/me",
                async (
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetMyKycStatusQuery, KycMeDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new GetMyKycStatusQuery(user.UserId), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetMyKycProfile")
            .WithTags(Tags.Kyc)
            .RequireAuthorization()
            .Produces<KycMeDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}

internal sealed class GetMyKycLimitsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/kyc/me/limits",
                async (
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices]
                        IQueryHandler<GetMyLimitsQuery, IReadOnlyList<KycLimitUsageDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new GetMyLimitsQuery(user.UserId), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetMyKycLimits")
            .WithTags(Tags.Kyc)
            .RequireAuthorization()
            .Produces<IReadOnlyList<KycLimitUsageDto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}

internal sealed class SubmitKycEndpoint : IEndpoint
{
    public sealed record SubmitKycRequest(int Tier);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/kyc/submit",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] SubmitKycRequest request,
                    IUserContext user,
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<SubmitKycCommand, KycProfileDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new SubmitKycCommand(
                            user.UserId,
                            request.Tier,
                            http.Connection.RemoteIpAddress?.ToString(),
                            http.Request.Headers.UserAgent.ToString()
                        ),
                        cancellationToken
                    );
                    return result.Match(profile => Results.Created("/api/kyc/me", profile));
                }
            )
            .WithName("SubmitKyc")
            .WithTags(Tags.Kyc)
            .RequireAuthorization()
            .Produces<KycProfileDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status409Conflict);
}

/// <summary>
/// Provider webhook receiver (KYC-002): HMAC-SHA256 of the raw body in <c>X-Signature</c>, processed
/// idempotently by event id. Anonymous by design — the signature is the authentication.
/// </summary>
internal sealed class KycWebhookEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost("api/kyc/webhook", HandleAsync)
            .WithName("KycWebhook")
            .WithTags(Tags.Kyc)
            .AllowAnonymous()
            .Produces(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

    private static async Task<IResult> HandleAsync(
        HttpContext http,
        [Microsoft.AspNetCore.Mvc.FromServices] IOptions<KycOptions> options,
        [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<HandleKycWebhookCommand> handler,
        CancellationToken cancellationToken
    )
    {
        var secret = options.Value.WebhookSecret;
        if (string.IsNullOrEmpty(secret))
        {
            return KycErrors.WebhookNotConfigured.ToProblem();
        }

        using var reader = new StreamReader(http.Request.Body);
        var body = await reader.ReadToEndAsync(cancellationToken);

        if (
            !KycWebhookSigner.Verify(
                secret,
                System.Text.Encoding.UTF8.GetBytes(body),
                http.Request.Headers[KycWebhookSigner.SignatureHeader]
            )
        )
        {
            return KycErrors.WebhookSignatureInvalid.ToProblem();
        }

        KycWebhookPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<KycWebhookPayload>(
                body,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
            );
        }
        catch (JsonException)
        {
            return KycErrors.WebhookPayloadInvalid.ToProblem();
        }

        if (payload is null)
        {
            return KycErrors.WebhookPayloadInvalid.ToProblem();
        }

        var result = await handler.Handle(new HandleKycWebhookCommand(payload), cancellationToken);
        return result.Match(() => Results.Ok());
    }
}

/// <summary>Dev/test-only decision driver for the simulated provider (KYC-002). Runs the real webhook path in-process.</summary>
internal sealed class SimulateKycDecisionEndpoint : IEndpoint
{
    public sealed record SimulateKycDecisionRequest(string ProviderReference, string Outcome, string? Reason);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/kyc/simulate/decision",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] SimulateKycDecisionRequest request,
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices] IOptions<KycOptions> options,
                    [Microsoft.AspNetCore.Mvc.FromServices] IKycProvider provider,
                    [Microsoft.AspNetCore.Mvc.FromServices]
                        ICommandHandler<SimulateKycDecisionCommand, KycProfileDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    // Gated by configuration: only meaningful with simulated/fake providers.
                    if (options.Value.Provider is not (KycProviderKind.Simulated or KycProviderKind.Fake))
                    {
                        return KycErrors.ProviderDisabled.ToProblem();
                    }

                    if (provider is SimulatedKycProvider simulated)
                    {
                        simulated.SetOutcome(
                            request.ProviderReference,
                            KycWebhookSigner.ParseOutcome(request.Outcome),
                            request.Reason
                        );
                    }
                    else if (provider is FakeKycProvider fake)
                    {
                        var outcome = KycWebhookSigner.ParseOutcome(request.Outcome);
                        var (answer, rejectType) = outcome switch
                        {
                            KycProviderOutcome.Approved => ("GREEN", (string?)null),
                            KycProviderOutcome.Rejected => ("RED", "FINAL"),
                            KycProviderOutcome.ReviewNeeded => (null, null),
                            _ => (null, null),
                        };
                        fake.SetReview(
                            request.ProviderReference,
                            new ProviderApplicantReview(
                                outcome == KycProviderOutcome.Init
                                    ? ProviderReviewStatus.Init
                                    : ProviderReviewStatus.Completed,
                                answer,
                                rejectType,
                                [],
                                request.Reason,
                                null
                            )
                        );
                    }

                    var result = await handler.Handle(
                        new SimulateKycDecisionCommand(
                            user.UserId,
                            request.ProviderReference,
                            request.Outcome,
                            request.Reason
                        ),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("SimulateKycDecision")
            .WithTags(Tags.Kyc)
            .RequireAuthorization()
            .Produces<KycProfileDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
}
