using MediatR;

namespace ClaimsModule.Application.Abstractions.Messaging;

public interface IQuery<out TResponse> : IRequest<TResponse>;
