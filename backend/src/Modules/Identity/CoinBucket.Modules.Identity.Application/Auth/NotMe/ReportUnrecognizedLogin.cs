using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using FluentValidation;

namespace CoinBucket.Modules.Identity.Application.Auth.NotMe;

public sealed record ReportUnrecognizedLoginCommand(string Token) : ICommand;

internal sealed class ReportUnrecognizedLoginValidator : AbstractValidator<ReportUnrecognizedLoginCommand>
{
    public ReportUnrecognizedLoginValidator()
    {
        RuleFor(x => x.Token).NotEmpty();
    }
}

internal sealed class ReportUnrecognizedLoginHandler(INotMeService notMeService)
    : ICommandHandler<ReportUnrecognizedLoginCommand>
{
    public async Task<Result> Handle(ReportUnrecognizedLoginCommand command, CancellationToken cancellationToken)
    {
        await notMeService.ReportAsync(command.Token, cancellationToken);
        return Result.Success();
    }
}
