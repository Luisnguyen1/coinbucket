namespace CoinBucket.Modules.Identity.Application.Abstractions;

/// <summary>Result of a per-account throttle check.</summary>
public sealed record ThrottleDecision(bool IsAllowed)
{
    public static readonly ThrottleDecision Allowed = new(true);

    public static readonly ThrottleDecision Blocked = new(false);
}

/// <summary>Limits credential attempts per account, independently of the caller's IP.</summary>
public interface IAuthThrottle
{
    Task<ThrottleDecision> HitAsync(string action, string subject, CancellationToken cancellationToken);
}
