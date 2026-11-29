using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.ReferenceData.Dtos;

namespace ClaimsModule.Application.ReferenceData.Queries.SearchPolicies;

public sealed record SearchPoliciesQuery(string Q) : IQuery<IReadOnlyList<PolicyDto>>
{
    public const int MaxResults = 20;
}
