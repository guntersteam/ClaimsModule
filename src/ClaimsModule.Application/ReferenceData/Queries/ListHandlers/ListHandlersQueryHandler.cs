using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Common;
using ClaimsModule.Application.ReferenceData.Dtos;

namespace ClaimsModule.Application.ReferenceData.Queries.ListHandlers;

public sealed class ListHandlersQueryHandler(IUserDirectory userDirectory, ICurrentUser currentUser) : IQueryHandler<ListHandlersQuery, IReadOnlyList<HandlerDto>>
{
    public async Task<IReadOnlyList<HandlerDto>> Handle(ListHandlersQuery query, CancellationToken cancellationToken)
    {
        var users = await userDirectory.ListAsync(currentUser.RequireOrganisationId(), cancellationToken);
        return users.OrderBy(u => u.DisplayName, StringComparer.OrdinalIgnoreCase).Select(u => new HandlerDto(u.UserId, u.DisplayName, u.Role)).ToList();
    }
}
