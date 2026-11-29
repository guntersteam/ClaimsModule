using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.ReferenceData.Abstractions;
using ClaimsModule.Application.ReferenceData.Dtos;

namespace ClaimsModule.Application.ReferenceData.Queries.SearchPolicies;

public sealed class SearchPoliciesQueryHandler(IReferenceDataQueries queries) : IQueryHandler<SearchPoliciesQuery, IReadOnlyList<PolicyDto>>
{
    public Task<IReadOnlyList<PolicyDto>> Handle(SearchPoliciesQuery query, CancellationToken cancellationToken) =>
        queries.SearchPoliciesAsync(query.Q.Trim(), SearchPoliciesQuery.MaxResults, cancellationToken);
}
