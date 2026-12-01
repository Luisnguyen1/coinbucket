using System.Globalization;
using System.Text;
using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Audit.Application.AuditTrail;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Audit.Infrastructure.Endpoints;

internal static class Tags
{
    public const string Audit = "Audit";
    public const string Account = "Account";
}

internal sealed class SearchAuditEntriesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/audit",
                async (
                    Guid? actorUserId,
                    string? subjectType,
                    Guid? subjectId,
                    string? action,
                    DateTimeOffset? from,
                    DateTimeOffset? to,
                    int? page,
                    int? pageSize,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<SearchAuditEntriesQuery, PagedResult<AuditEntryDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new SearchAuditEntriesQuery(
                            new AuditEntryFilter(actorUserId, subjectType, subjectId, action, from, to),
                            page ?? 1,
                            pageSize ?? 50
                        ),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("SearchAuditEntries")
            .WithTags(Tags.Audit)
            .RequireAuthorization(AuditAuthorizationPolicies.Admin)
            .Produces<PagedResult<AuditEntryDto>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}

internal sealed class VerifyAuditChainEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/audit/verify",
                async (IQueryHandler<VerifyAuditChainQuery, AuditChainVerificationDto> handler, CancellationToken ct) =>
                {
                    var result = await handler.Handle(new VerifyAuditChainQuery(), ct);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("VerifyAuditChain")
            .WithTags(Tags.Audit)
            .RequireAuthorization(AuditAuthorizationPolicies.Admin)
            .Produces<AuditChainVerificationDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}

internal sealed class ExportAuditEntriesEndpoint : IEndpoint
{
    private const string CsvContentType = "text/csv; charset=utf-8";

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/audit/export",
                async (
                    Guid? actorUserId,
                    string? subjectType,
                    Guid? subjectId,
                    string? action,
                    DateTimeOffset? from,
                    DateTimeOffset? to,
                    int? maxRows,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<ExportAuditEntriesQuery, IReadOnlyList<AuditEntryDto>> handler,
                    HttpResponse response,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new ExportAuditEntriesQuery(
                            new AuditEntryFilter(actorUserId, subjectType, subjectId, action, from, to),
                            maxRows ?? 10_000
                        ),
                        cancellationToken
                    );

                    response.Headers.ContentDisposition =
                        $"attachment; filename=\"audit-export-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}.csv\"";
                    return result.Match(entries =>
                        Results.Text(AuditCsv.ToCsv(entries), CsvContentType, Encoding.UTF8)
                    );
                }
            )
            .WithName("ExportAuditEntries")
            .WithTags(Tags.Audit)
            .RequireAuthorization(AuditAuthorizationPolicies.Compliance)
            .Produces<string>(contentType: CsvContentType)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}

/// <summary>RFC 4180 escaping: quote a field when needed, doubling embedded quotes.</summary>
internal static class AuditCsv
{
    private static readonly string[] Header =
    [
        "id",
        "occurred_at",
        "actor_type",
        "actor_user_id",
        "action",
        "subject_type",
        "subject_id",
        "ip_address",
        "user_agent",
        "before_json",
        "after_json",
        "previous_hash",
        "hash",
    ];

    public static string ToCsv(IReadOnlyList<AuditEntryDto> entries)
    {
        var builder = new StringBuilder(256 * (entries.Count + 1)).AppendLine(string.Join(",", Header));

        foreach (var e in entries)
        {
            builder
                .Append(Field(e.Id.ToString()))
                .Append(',')
                .Append(Field(e.OccurredAt.ToString("O", CultureInfo.InvariantCulture)))
                .Append(',')
                .Append(Field(e.ActorType))
                .Append(',')
                .Append(Field(e.ActorUserId?.ToString()))
                .Append(',')
                .Append(Field(e.Action))
                .Append(',')
                .Append(Field(e.SubjectType))
                .Append(',')
                .Append(Field(e.SubjectId?.ToString()))
                .Append(',')
                .Append(Field(e.IpAddress))
                .Append(',')
                .Append(Field(e.UserAgent))
                .Append(',')
                .Append(Field(e.BeforeJson))
                .Append(',')
                .Append(Field(e.AfterJson))
                .Append(',')
                .Append(Field(e.PreviousHash))
                .Append(',')
                .Append(Field(e.Hash))
                .AppendLine();
        }

        return builder.ToString();
    }

    internal static string Field(string? value)
    {
        value ??= string.Empty;
        return value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r')
            ? $"\"{value.Replace("\"", "\"\"")}\""
            : value;
    }
}
