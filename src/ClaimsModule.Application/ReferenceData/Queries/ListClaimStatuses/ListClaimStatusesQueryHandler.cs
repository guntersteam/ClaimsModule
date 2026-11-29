using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.ReferenceData.Dtos;
using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Application.ReferenceData.Queries.ListClaimStatuses;

public sealed class ListClaimStatusesQueryHandler : IQueryHandler<ListClaimStatusesQuery, IReadOnlyList<ClaimStatusDto>>
{
    public Task<IReadOnlyList<ClaimStatusDto>> Handle(ListClaimStatusesQuery query, CancellationToken cancellationToken)
    {
        IReadOnlyList<ClaimStatusDto> statuses = ClaimStatusTransitions.All().Select(p => new ClaimStatusDto(p.Key, p.Value)).ToList();
        return Task.FromResult(statuses);
    }
}
