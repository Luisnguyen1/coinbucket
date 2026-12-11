using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Market.Application.Analysis;

namespace CoinBucket.Modules.Market.Application.Abstractions;

public sealed record OpenRouterChatCompletion(string Content, string ModelUsed);

public interface IOpenRouterClient
{
    IReadOnlyList<AiModelOptionDto> GetConfiguredModels();

    Task<Result<OpenRouterChatCompletion>> CompleteChatAsync(
        IReadOnlyList<AiChatMessageDto> messages,
        string? preferredModel,
        CancellationToken cancellationToken
    );
}
