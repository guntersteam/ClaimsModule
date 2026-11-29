using MediatR;

namespace ClaimsModule.Application.Abstractions.Messaging;

public interface ICommand<out TResponse> : IRequest<TResponse>, IBaseCommand;
