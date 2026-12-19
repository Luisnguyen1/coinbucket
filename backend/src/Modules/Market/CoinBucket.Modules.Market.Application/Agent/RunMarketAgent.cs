using System.Text.RegularExpressions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Market.Domain.Coins;
using FluentValidation;

namespace CoinBucket.Modules.Market.Application.Agent;

/// <summary>
/// Runs the CoinBucket market agent for one user turn and streams its progress (model text, tool calls,
/// results) as <see cref="AgentEvent"/>s.
/// </summary>
/// <param name="UserId">Signed-in caller (enables personal tools), or null for anonymous visitors.</param>
/// <param name="FocusSlugs">Coins pinned in the UI, used when the user says "this coin".</param>
/// <param name="Model">Preferred model; ignored unless it is one of the configured models.</param>
public sealed record RunMarketAgentCommand(
    Guid? UserId,
    IReadOnlyList<AgentChatMessage> Messages,
    IReadOnlyList<string>? FocusSlugs = null,
    string Language = "vi",
    string Interval = "1h",
    string Methodology = "comprehensive",
    string? Model = null
) : ICommand<IAsyncEnumerable<AgentEvent>>;

internal sealed partial class RunMarketAgentValidator : AbstractValidator<RunMarketAgentCommand>
{
    public const int MaxMessages = 24;
    public const int MaxUserMessageLength = 4000;
    public const int MaxAssistantMessageLength = 24000;

    internal static readonly string[] Methodologies =
    [
        "comprehensive",
        "technical",
        "fundamental",
        "comparative",
        "outlook",
    ];

    public RunMarketAgentValidator()
    {
        RuleFor(c => c.Messages)
            .NotEmpty()
            .WithMessage("At least one chat message is required.")
            .Must(m => m.Count <= MaxMessages)
            .WithMessage($"At most {MaxMessages} messages per request.")
            .Must(m => m.Count > 0 && string.Equals(m[^1]?.Role?.Trim(), "user", StringComparison.OrdinalIgnoreCase))
            .WithMessage("The last message must come from the user.");

        RuleForEach(c => c.Messages)
            .NotNull()
            .ChildRules(msg =>
            {
                msg.RuleFor(m => m.Role)
                    .Must(r => r?.Trim().ToLowerInvariant() is "user" or "assistant")
                    .WithMessage("Message role must be 'user' or 'assistant'.");
                msg.RuleFor(m => m.Content).NotEmpty();
                msg.RuleFor(m => m.Content)
                    .MaximumLength(MaxUserMessageLength)
                    .When(m => string.Equals(m.Role?.Trim(), "user", StringComparison.OrdinalIgnoreCase));
                msg.RuleFor(m => m.Content)
                    .MaximumLength(MaxAssistantMessageLength)
                    .When(m => string.Equals(m.Role?.Trim(), "assistant", StringComparison.OrdinalIgnoreCase));
            });

        RuleFor(c => c.FocusSlugs)
            .Must(s => s is null || (s.Count <= 4 && s.All(slug => slug is not null && SlugPattern().IsMatch(slug))))
            .WithMessage("At most 4 focus coins, given as lowercase slugs.");

        RuleFor(c => c.Language)
            .Must(l => l?.Trim().ToLowerInvariant() is "vi" or "en")
            .WithMessage("Language must be 'vi' or 'en'.");

        RuleFor(c => c.Interval)
            .Must(i => CandleInterval.TryParse(i, out _))
            .WithMessage($"Interval must be one of: {string.Join(", ", CandleInterval.All.Select(i => i.Code))}.");

        RuleFor(c => c.Methodology)
            .Must(m => Methodologies.Contains(m?.Trim().ToLowerInvariant()))
            .WithMessage($"Methodology must be one of: {string.Join(", ", Methodologies)}.");

        RuleFor(c => c.Model).MaximumLength(200);
    }

    [GeneratedRegex("^[a-z0-9-]{1,128}$")]
    private static partial Regex SlugPattern();
}

internal sealed class RunMarketAgentHandler(MarketAgent agent)
    : ICommandHandler<RunMarketAgentCommand, IAsyncEnumerable<AgentEvent>>
{
    // The stream is lazy: the agent starts when the endpoint begins writing the response, inside the request scope.
    public Task<Result<IAsyncEnumerable<AgentEvent>>> Handle(
        RunMarketAgentCommand command,
        CancellationToken cancellationToken
    ) => Task.FromResult(Result.Success(agent.RunAsync(command, cancellationToken)));
}
