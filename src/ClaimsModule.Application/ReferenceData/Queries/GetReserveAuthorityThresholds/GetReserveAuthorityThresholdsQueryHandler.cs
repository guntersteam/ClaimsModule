using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.ReferenceData.Dtos;
using ClaimsModule.Domain.Reserves;

namespace ClaimsModule.Application.ReferenceData.Queries.GetReserveAuthorityThresholds;

public sealed class GetReserveAuthorityThresholdsQueryHandler : IQueryHandler<GetReserveAuthorityThresholdsQuery, ReserveAuthorityThresholdsDto>
{
    public Task<ReserveAuthorityThresholdsDto> Handle(GetReserveAuthorityThresholdsQuery query, CancellationToken cancellationToken) =>
        Task.FromResult(new ReserveAuthorityThresholdsDto(
            ReserveAuthority.AutoApprovalLimit.Amount,
            ReserveAuthority.SupervisorLimit.Amount,
            ReserveAuthority.ManagerLimit.Amount,
            ReserveAuthority.AggregateClaimLimit.Amount));
}
