namespace CoinBucket.BuildingBlocks.Domain.Results;

public enum ErrorType
{
    Failure,
    Validation,
    NotFound,
    Conflict,
    Unauthorized,
    Forbidden,
    TooManyRequests,
    Unavailable,
}

/// <summary>
/// An expected business failure. Codes are stable, dotted identifiers (e.g. "Market.CoinNotFound")
/// that clients may rely on; descriptions are human readable.
/// </summary>
public record Error(string Code, string Description, ErrorType Type)
{
    public static readonly Error None = new(string.Empty, string.Empty, ErrorType.Failure);

    public static Error Failure(string code, string description) => new(code, description, ErrorType.Failure);

    public static Error NotFound(string code, string description) => new(code, description, ErrorType.NotFound);

    public static Error Conflict(string code, string description) => new(code, description, ErrorType.Conflict);

    public static Error Unauthorized(string code, string description) => new(code, description, ErrorType.Unauthorized);

    public static Error Forbidden(string code, string description) => new(code, description, ErrorType.Forbidden);

    public static Error TooManyRequests(string code, string description) =>
        new(code, description, ErrorType.TooManyRequests);

    public static Error Unavailable(string code, string description) => new(code, description, ErrorType.Unavailable);
}

/// <summary>Validation failure carrying field-level messages (property name -> messages).</summary>
public sealed record ValidationError(IReadOnlyDictionary<string, string[]> Errors)
    : Error("General.Validation", "One or more validation errors occurred.", ErrorType.Validation);
