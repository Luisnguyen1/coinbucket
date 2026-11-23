using CoinBucket.Modules.PublicApi.Application.ListenKeys;

namespace CoinBucket.Modules.PublicApi.UnitTests;

/// <summary>The listen-key lifecycle (API-002) against an in-memory store.</summary>
public class ListenKeyServiceTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly FakeStore _store = new();
    private readonly ListenKeyService _service = new(new FakeStore());

    public ListenKeyServiceTests() => _service = new ListenKeyService(_store);

    [Fact]
    public async Task Issue_returns_a_unique_opaque_key_bound_to_the_user()
    {
        var user = Guid.NewGuid();

        var first = await _service.IssueAsync(user, Ct);
        var second = await _service.IssueAsync(user, Ct);

        first.IsSuccess.ShouldBeTrue();
        second.IsSuccess.ShouldBeTrue();
        first.Value.ShouldStartWith("cbk_listen_");
        second.Value.ShouldNotBe(first.Value);
        _store.Stored.TryGetValue(ListenKeyService.Hash(first.Value!), out var bound).ShouldBeTrue();
        bound.ShouldBe(user);
        // Only the hash is persisted — the raw key never reaches the store.
        _store.Stored.Keys.ShouldNotContain(first.Value!);
    }

    [Fact]
    public async Task Extend_slides_the_expiry_of_a_live_key()
    {
        var key = (await _service.IssueAsync(Guid.NewGuid(), Ct)).Value!;

        var extend = await _service.ExtendAsync(key, Ct);

        extend.IsSuccess.ShouldBeTrue();
        _store.Extended[ListenKeyService.Hash(key)].ShouldBe(ListenKeyService.TimeToLive);
    }

    [Fact]
    public async Task Extend_of_an_expired_or_unknown_key_fails_with_listen_key_not_found()
    {
        var expired = (await _service.IssueAsync(Guid.NewGuid(), Ct)).Value!;
        _store.Stored.Remove(ListenKeyService.Hash(expired));

        var missing = await _service.ExtendAsync(expired, Ct);
        missing.IsFailure.ShouldBeTrue();
        missing.Error.Code.ShouldBe("PublicApi.ListenKeyNotFound");

        var noKey = await _service.ExtendAsync(" ", Ct);
        noKey.IsFailure.ShouldBeTrue();
        noKey.Error.Code.ShouldBe("PublicApi.MissingListenKey");
    }

    [Fact]
    public async Task Revoke_removes_the_key_and_a_second_revoke_fails()
    {
        var key = (await _service.IssueAsync(Guid.NewGuid(), Ct)).Value!;

        (await _service.RevokeAsync(key, Ct)).IsSuccess.ShouldBeTrue();
        _store.Stored.ContainsKey(ListenKeyService.Hash(key)).ShouldBeFalse();

        var again = await _service.RevokeAsync(key, Ct);
        again.IsFailure.ShouldBeTrue();
        again.Error.Code.ShouldBe("PublicApi.ListenKeyNotFound");
    }

    private sealed class FakeStore : IListenKeyStore
    {
        public readonly Dictionary<string, Guid> Stored = new();

        public readonly Dictionary<string, TimeSpan> Extended = new();

        public Task SaveAsync(
            string keyHash,
            Guid userId,
            TimeSpan timeToLive,
            CancellationToken cancellationToken = default
        )
        {
            Stored[keyHash] = userId;
            return Task.CompletedTask;
        }

        public Task<bool> ExtendAsync(
            string keyHash,
            TimeSpan timeToLive,
            CancellationToken cancellationToken = default
        )
        {
            if (!Stored.ContainsKey(keyHash))
            {
                return Task.FromResult(false);
            }

            Extended[keyHash] = timeToLive;
            return Task.FromResult(true);
        }

        public Task<bool> RemoveAsync(string keyHash, CancellationToken cancellationToken = default) =>
            Task.FromResult(Stored.Remove(keyHash));
    }
}
