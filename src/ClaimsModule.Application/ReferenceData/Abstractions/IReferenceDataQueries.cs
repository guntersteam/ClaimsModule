using ClaimsModule.Application.ReferenceData.Dtos;
using ClaimsModule.Domain.ReferenceData;

namespace ClaimsModule.Application.ReferenceData.Abstractions;

public interface IReferenceDataQueries
{
    Task<IReadOnlyList<CauseOfLossCodeDto>> ListActiveCauseOfLossCodesAsync(PerilCategory? perilCategory, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PolicyDto>> SearchPoliciesAsync(string term, int maxResults, CancellationToken cancellationToken = default);
}
