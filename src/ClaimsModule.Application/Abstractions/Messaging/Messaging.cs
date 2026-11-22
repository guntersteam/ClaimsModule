using MediatR;

namespace ClaimsModule.Application.Abstractions.Messaging;

/// <summary>Marker for state-changing requests. Commands run inside a unit-of-work transaction.</summary>
public interface IBaseCommand;

public interface ICommand<out TResponse> : IRequest<TResponse>, IBaseCommand;

/// <summary>Read-only request. Queries never change state and are not wrapped in a transaction.</summary>
public interface IQuery<out TResponse> : IRequest<TResponse>;

public interface ICommandHandler<in TCommand, TResponse> : IRequestHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>;

public interface IQueryHandler<in TQuery, TResponse> : IRequestHandler<TQuery, TResponse>
    where TQuery : IQuery<TResponse>;
