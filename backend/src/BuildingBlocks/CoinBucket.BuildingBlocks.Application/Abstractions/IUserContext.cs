namespace CoinBucket.BuildingBlocks.Application.Abstractions;

/// <summary>The authenticated caller of the current request.</summary>
public interface IUserContext
{
    bool IsAuthenticated { get; }

    /// <summary>The user's id. Throws when the request is anonymous.</summary>
    Guid UserId { get; }
}
