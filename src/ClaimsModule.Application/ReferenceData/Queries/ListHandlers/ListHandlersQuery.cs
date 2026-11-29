using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.ReferenceData.Dtos;

namespace ClaimsModule.Application.ReferenceData.Queries.ListHandlers;

public sealed record ListHandlersQuery : IQuery<IReadOnlyList<HandlerDto>>;
