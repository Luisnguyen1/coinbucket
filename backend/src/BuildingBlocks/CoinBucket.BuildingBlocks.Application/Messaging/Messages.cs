using CoinBucket.BuildingBlocks.Domain.Results;

namespace CoinBucket.BuildingBlocks.Application.Messaging;

/// <summary>Marker for anything that is a command (used by cross-cutting behaviors).</summary>
public interface IBaseCommand;

/// <summary>Changes state. Handled by an <see cref="ICommandHandler{TCommand}"/> returning <see cref="Result"/>.</summary>
public interface ICommand : IBaseCommand;

/// <summary>Changes state and returns a value.</summary>
public interface ICommand<TResponse> : IBaseCommand;

/// <summary>Reads state, never changes it.</summary>
public interface IQuery<TResponse>;

public interface ICommandHandler<in TCommand>
    where TCommand : ICommand
{
    Task<Result> Handle(TCommand command, CancellationToken cancellationToken);
}

public interface ICommandHandler<in TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    Task<Result<TResponse>> Handle(TCommand command, CancellationToken cancellationToken);
}

public interface IQueryHandler<in TQuery, TResponse>
    where TQuery : IQuery<TResponse>
{
    Task<Result<TResponse>> Handle(TQuery query, CancellationToken cancellationToken);
}
