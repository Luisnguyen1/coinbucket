using System.Text.Json;
using CoinBucket.BuildingBlocks.Application.Idempotency;
using Microsoft.AspNetCore.Http;

namespace CoinBucket.BuildingBlocks.Infrastructure.Http;

/// <summary>
/// Endpoint filter implementing the <c>Idempotency-Key</c> header contract (LED-003 / ADR-0005).
/// Add it per endpoint with <c>.AddEndpointFilter&lt;IdempotencyKeyFilter&gt;()</c> on money-moving
/// routes; endpoints without the header are unaffected.
///
/// Behavior:
/// - No header → executes normally.
/// - Header + completed record → replays the stored status/body instead of re-executing.
/// - Header + in-flight record (concurrent duplicate) → waits (250 ms poll, ≤ 30 s) for the winner
///   to complete, then replays; a record still in flight after the wait (or older than 2 minutes,
///   meaning the winner crashed) yields 409 so the client can retry with a fresh key.
/// - 5xx or exception → the in-flight marker is removed so a retry executes anew.
///
/// The stored body is the JSON serialization of the handler result's value (web defaults); replay is
/// semantically identical, not byte-identical. Database-level idempotency (unique business keys in
/// the ledger) remains the source of truth for money moves — this filter is the HTTP replay layer.
/// </summary>
public sealed class IdempotencyKeyFilter(IIdempotencyStore store, TimeProvider timeProvider) : IEndpointFilter
{
    /// <summary>The header clients send to make a request safely repeatable.</summary>
    public const string HeaderName = "Idempotency-Key";

    private const int MaxKeyLength = 128;
    private static readonly TimeSpan ConcurrentWaitLimit = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan StaleInFlightAge = TimeSpan.FromMinutes(2);
    private static readonly JsonSerializerOptions ReplayJsonOptions = new(JsonSerializerDefaults.Web);

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var cancellationToken = http.RequestAborted;

        var key = http.Request.Headers[HeaderName].ToString().Trim();
        if (key.Length == 0)
        {
            return await next(context);
        }

        if (key.Length > MaxKeyLength)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: $"The {HeaderName} header must be at most {MaxKeyLength} characters."
            );
        }

        var method = http.Request.Method;
        var path = http.Request.Path.ToString();

        var existing = await store.FindAsync(method, path, key, cancellationToken);
        if (existing is { IsCompleted: true })
        {
            return Replay(existing);
        }

        if (existing is not null)
        {
            // In flight: a crashed winner's marker is taken over, a live one is awaited.
            if (timeProvider.GetUtcNow() - existing.CreatedAt > StaleInFlightAge)
            {
                await store.AbandonAsync(method, path, key, cancellationToken);
                existing = null;
            }
            else
            {
                var completed = await WaitForCompletionAsync(method, path, key, cancellationToken);
                if (completed is null)
                {
                    return InProgress();
                }

                return Replay(completed);
            }
        }

        if (!await store.TryBeginAsync(method, path, key, cancellationToken))
        {
            var completed = await WaitForCompletionAsync(method, path, key, cancellationToken);
            return completed is null ? InProgress() : Replay(completed);
        }

        object? result;
        try
        {
            result = await next(context);
        }
        catch
        {
            await store.AbandonAsync(method, path, key, CancellationToken.None);
            throw;
        }

        var statusCode = (result as IStatusCodeHttpResult)?.StatusCode ?? StatusCodes.Status200OK;
        if (statusCode >= 500)
        {
            await store.AbandonAsync(method, path, key, CancellationToken.None);
            return result;
        }

        await store.CompleteAsync(method, path, key, statusCode, SerializeResponseBody(result), CancellationToken.None);
        return result;
    }

    private async Task<IdempotencyRecord?> WaitForCompletionAsync(
        string method,
        string path,
        string key,
        CancellationToken cancellationToken
    )
    {
        var deadline = timeProvider.GetUtcNow() + ConcurrentWaitLimit;
        while (timeProvider.GetUtcNow() < deadline)
        {
            await Task.Delay(PollInterval, cancellationToken);
            var record = await store.FindAsync(method, path, key, cancellationToken);
            if (record is null)
            {
                return null;
            }

            if (record.IsCompleted)
            {
                return record;
            }
        }

        return null;
    }

    private static string? SerializeResponseBody(object? result)
    {
        if (result is not IValueHttpResult { Value: { } value })
        {
            return null;
        }

        return JsonSerializer.Serialize(value, value.GetType(), ReplayJsonOptions);
    }

    private static IResult Replay(IdempotencyRecord record) =>
        record.ResponseJson is null
            ? Results.StatusCode(record.StatusCode!.Value)
            : Results.Text(record.ResponseJson, "application/json", statusCode: record.StatusCode!.Value);

    private static IResult InProgress() =>
        Results.Problem(
            statusCode: StatusCodes.Status409Conflict,
            title: "A request with the same Idempotency-Key is still in progress. Retry later or with a new key."
        );
}
