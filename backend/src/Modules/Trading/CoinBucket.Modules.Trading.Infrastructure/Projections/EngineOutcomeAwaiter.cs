using System.Collections.Concurrent;
using CoinBucket.Modules.Trading.Application.Abstractions;

namespace CoinBucket.Modules.Trading.Infrastructure.Projections;

/// <summary>
/// Bridges the engine's asynchronous outcomes back to the placement handler (pinned FE contract: the 202
/// body carries new|rejected + reason). Waiters register before submit; the projection service completes
/// them with the FIRST event carrying the order id. Entries are removed on completion, timeout or abandon.
/// </summary>
public sealed class EngineOutcomeAwaiter : IEngineOutcomeAwaiter
{
    private readonly ConcurrentDictionary<Guid, TaskCompletionSource<(string Status, string? Reason)>> _waiters = new();

    public void Register(Guid orderId) =>
        _waiters.GetOrAdd(orderId, _ => new(TaskCreationOptions.RunContinuationsAsynchronously));

    public async Task<(string Status, string? Reason)?> WaitForFirstOutcomeAsync(
        Guid orderId,
        TimeSpan timeout,
        CancellationToken cancellationToken
    )
    {
        if (!_waiters.TryGetValue(orderId, out var source))
        {
            return null;
        }

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(timeout);
            await Task.WhenAny(source.Task, Task.Delay(Timeout.InfiniteTimeSpan, cts.Token)).ConfigureAwait(false);
            return source.Task.IsCompleted ? source.Task.Result : null;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        finally
        {
            _waiters.TryRemove(orderId, out _);
        }
    }

    /// <summary>Drops a waiter whose submission failed before reaching the engine (no outcome will arrive).</summary>
    public void Abandon(Guid orderId) => _waiters.TryRemove(orderId, out _);

    internal void Complete(Guid orderId, string status, string? reason)
    {
        if (_waiters.TryRemove(orderId, out var source))
        {
            source.TrySetResult((status, reason));
        }
    }
}
