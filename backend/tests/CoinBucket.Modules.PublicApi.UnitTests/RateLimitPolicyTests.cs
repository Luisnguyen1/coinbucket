using CoinBucket.Modules.PublicApi.Application.RateLimiting;

namespace CoinBucket.Modules.PublicApi.UnitTests;

/// <summary>Fixed-window and escalation math of the weighted limiter (API-003).</summary>
public class RateLimitPolicyTests
{
    // Epoch ms helpers: window index = epochSeconds / 60.
    private static long Ms(long seconds) => seconds * 1000;

    [Fact]
    public void WindowOf_groups_timestamps_into_60_second_buckets()
    {
        RateLimitPolicy.WindowOf(Ms(0)).ShouldBe(0);
        RateLimitPolicy.WindowOf(Ms(59)).ShouldBe(0);
        RateLimitPolicy.WindowOf(Ms(60)).ShouldBe(1);
        RateLimitPolicy.WindowOf(Ms(119_999)).ShouldBe(1999);
    }

    [Fact]
    public void SecondsToNextWindow_is_the_429_RetryAfter_value()
    {
        RateLimitPolicy.SecondsToNextWindow(Ms(0)).ShouldBe(60);
        RateLimitPolicy.SecondsToNextWindow(Ms(30)).ShouldBe(30);
        RateLimitPolicy.SecondsToNextWindow(Ms(59)).ShouldBe(1);
    }

    [Fact]
    public void Evaluate_allows_weight_up_to_the_limit_exactly()
    {
        var now = Ms(1000);

        RateLimitPolicy.Evaluate(1200, 1200, now).Verdict.ShouldBe(RateLimitVerdict.Allowed);
        RateLimitPolicy.Evaluate(1201, 1200, now).Verdict.ShouldBe(RateLimitVerdict.TooManyRequests);
    }

    [Fact]
    public void Evaluate_reports_used_weight_and_retry_after()
    {
        var decision = RateLimitPolicy.Evaluate(1500, 1200, Ms(30));

        decision.UsedWeight.ShouldBe(1500);
        decision.RetryAfterSeconds.ShouldBe(30);
    }

    [Fact]
    public void Third_offense_inside_the_window_triggers_the_block()
    {
        RateLimitPolicy.ShouldBlock(1).ShouldBeFalse();
        RateLimitPolicy.ShouldBlock(2).ShouldBeFalse();
        RateLimitPolicy.ShouldBlock(3).ShouldBeTrue("the third 429 blocks the caller for 2 minutes");
    }

    [Fact]
    public void Remaining_block_seconds_is_clamped_to_the_block_length()
    {
        RateLimitPolicy.RemainingBlockSeconds(0).ShouldBe(0);
        RateLimitPolicy.RemainingBlockSeconds(45).ShouldBe(45);
        RateLimitPolicy.RemainingBlockSeconds(999).ShouldBe(RateLimitPolicy.BlockSeconds);
    }
}
