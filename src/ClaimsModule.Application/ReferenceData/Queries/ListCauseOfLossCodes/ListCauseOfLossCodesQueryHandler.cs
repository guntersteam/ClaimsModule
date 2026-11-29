using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.ReferenceData.Abstractions;
using ClaimsModule.Application.ReferenceData.Dtos;

namespace ClaimsModule.Application.ReferenceData.Queries.ListCauseOfLossCodes;

public sealed class ListCauseOfLossCodesQueryHandler(IReferenceDataQueries queries)
    : IQueryHandler<ListCauseOfLossCodesQuery, IReadOnlyList<CauseOfLossCodeDto>>
{
    public Task<IReadOnlyList<CauseOfLossCodeDto>> Handle(ListCauseOfLossCodesQuery query, CancellationToken cancellationToken) =>
        queries.ListActiveCauseOfLossCodesAsync(query.PerilCategory, cancellationToken);
}
