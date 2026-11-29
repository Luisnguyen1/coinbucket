using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Domain.Users;

namespace CoinBucket.Modules.Identity.Application.Abstractions;

public interface INotMeService
{
    string CreateToken(Guid userId, Guid sessionId);

    Task<Result> ReportAsync(string token, CancellationToken cancellationToken);
}
