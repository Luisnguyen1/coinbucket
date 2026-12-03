using CoinBucket.BuildingBlocks.Domain.Results;
using Microsoft.AspNetCore.Http;

namespace CoinBucket.BuildingBlocks.Infrastructure.Http;

public static class ResultExtensions
{
    /// <summary>Maps a successful result with <paramref name="onSuccess"/>, a failure to RFC 7807 problem details.</summary>
    public static IResult Match<T>(this Result<T> result, Func<T, IResult> onSuccess) =>
        result.IsSuccess ? onSuccess(result.Value) : result.Error.ToProblem();

    public static IResult Match(this Result result, Func<IResult> onSuccess) =>
        result.IsSuccess ? onSuccess() : result.Error.ToProblem();

    public static IResult ToProblem(this Error error)
    {
        if (error is ValidationError validation)
        {
            return Results.ValidationProblem(
                validation.Errors.ToDictionary(e => e.Key, e => e.Value),
                title: validation.Description,
                extensions: new Dictionary<string, object?> { ["code"] = validation.Code }
            );
        }

        var status = error.Type switch
        {
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            ErrorType.TooManyRequests => StatusCodes.Status429TooManyRequests,
            ErrorType.Unavailable => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status400BadRequest,
        };

        return Results.Problem(
            statusCode: status,
            title: error.Description,
            extensions: new Dictionary<string, object?> { ["code"] = error.Code }
        );
    }
}
