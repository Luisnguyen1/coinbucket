using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Application.Webhooks;
using CoinBucket.Modules.Kyc.Domain;
using CoinBucket.Modules.Kyc.Domain.Verifications;
using CoinBucket.Modules.Kyc.Infrastructure.Providers.Fake;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Kyc.Infrastructure.Endpoints;

/// <summary>Dev-only endpoint to simulate provider review for the Fake provider (KYC-002).</summary>
internal sealed class DevKycEndpoints
{
    public sealed record SimulateReviewRequest(
        Guid VerificationId,
        string Answer,
        string? RejectType,
        IReadOnlyList<string>? RejectLabels,
        string? ClientComment
    );

    internal sealed class SimulateReviewEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            var env = app.ServiceProvider.GetRequiredService<IHostEnvironment>();
            if (!env.IsDevelopment())
            {
                return;
            }

            app.MapPost(
                    "api/kyc/dev/simulate-review",
                    async (
                        [FromBody] SimulateReviewRequest request,
                        [FromServices] IKycDbContext db,
                        [FromServices] FakeKycProvider provider,
                        [FromServices] IOptions<KycOptions> options,
                        [FromServices] ICommandHandler<ProcessKycWebhookCommand> handler,
                        CancellationToken cancellationToken
                    ) =>
                    {
                        if (options.Value.Provider != KycProviderKind.Fake)
                        {
                            return KycErrors.ProviderDisabled.ToProblem();
                        }

                        var verification = await db.Verifications.FindAsync([request.VerificationId], cancellationToken);
                        if (verification is null)
                        {
                            return KycErrors.VerificationNotFound.ToProblem();
                        }

                        var applicant = await db.Applicants.FindAsync([verification.ApplicantId], cancellationToken);
                        if (applicant?.ProviderApplicantId is null)
                        {
                            return KycErrors.ApplicantNotFound.ToProblem();
                        }

                        var reviewAnswer = request.Answer.Trim().ToUpperInvariant();
                        var rejectType = request.RejectType?.Trim().ToUpperInvariant();

                        provider.SetReview(
                            applicant.ProviderApplicantId,
                            new ProviderApplicantReview(
                                ProviderReviewStatus.Completed,
                                reviewAnswer switch { "GREEN" => "GREEN", "RED" => "RED", _ => null },
                                rejectType switch { "FINAL" => "FINAL", "RETRY" => "RETRY", _ => null },
                                request.RejectLabels ?? [],
                                request.ClientComment,
                                null
                            )
                        );

                        var webhookEvent = new KycWebhookEvent(
                            EventKey: $"dev-{Guid.CreateVersion7():N}",
                            Provider: "fake",
                            EventType: "applicantReviewed",
                            ProviderApplicantId: applicant.ProviderApplicantId,
                            ExternalUserId: applicant.UserId.ToString("N"),
                            LevelName: verification.ProviderLevelName,
                            ReviewAnswer: reviewAnswer switch { "GREEN" => "GREEN", "RED" => "RED", _ => null },
                            RejectType: rejectType switch { "FINAL" => "FINAL", "RETRY" => "RETRY", _ => null },
                            RejectLabels: request.RejectLabels ?? [],
                            ClientComment: request.ClientComment,
                            CorrelationId: null,
                            CreatedAt: DateTimeOffset.UtcNow
                        );

                        var result = await handler.Handle(new ProcessKycWebhookCommand(webhookEvent), cancellationToken);
                        return result.Match(() => Results.Ok());
                    }
                )
                .WithName("SimulateReview")
                .WithTags(Tags.Kyc)
                .AllowAnonymous()
                .Produces(StatusCodes.Status200OK)
                .ProducesProblem(StatusCodes.Status403Forbidden)
                .ProducesProblem(StatusCodes.Status404NotFound);
        }
    }
}
