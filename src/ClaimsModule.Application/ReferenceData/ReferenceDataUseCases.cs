using AutoMapper;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Common;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Policies;
using ClaimsModule.Domain.ReferenceData;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Shared;
using FluentValidation;

namespace ClaimsModule.Application.ReferenceData;

public sealed record CauseOfLossCodeDto(string Code, string Name, PerilCategory PerilCategory, int SortOrder);

public sealed record ClaimStatusDto(ClaimStatus Status, IReadOnlyList<ClaimStatus> ValidNextStatuses);

public sealed record PolicyDto(
    Guid PolicyId,
    string PolicyNumber,
    string ClientName,
    DateOnly EffectiveDate,
    DateOnly ExpirationDate,
    PolicyStatus Status,
    IReadOnlyList<string> CoverageTypes);

public sealed record HandlerDto(Guid UserId, string DisplayName, UserRole Role);

public interface IReferenceDataQueries
{
    Task<IReadOnlyList<CauseOfLossCodeDto>> ListActiveCauseOfLossCodesAsync(PerilCategory? perilCategory, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PolicyDto>> SearchPoliciesAsync(string term, int maxResults, CancellationToken cancellationToken = default);
}

public sealed class ReferenceDataMappingProfile : Profile
{
    public ReferenceDataMappingProfile()
    {
        CreateMap<CauseOfLossCode, CauseOfLossCodeDto>();
        CreateMap<Policy, PolicyDto>()
            .ForCtorParam(nameof(PolicyDto.PolicyId), o => o.MapFrom(p => p.Id))
            .ForCtorParam(nameof(PolicyDto.EffectiveDate), o => o.MapFrom(p => p.Period.EffectiveDate))
            .ForCtorParam(nameof(PolicyDto.ExpirationDate), o => o.MapFrom(p => p.Period.ExpirationDate));
    }
}

// [S] §10.3 GET /api/reference/cause-of-loss-codes.
public sealed record ListCauseOfLossCodesQuery(PerilCategory? PerilCategory) : IQuery<IReadOnlyList<CauseOfLossCodeDto>>;

public sealed class ListCauseOfLossCodesQueryHandler(IReferenceDataQueries queries)
    : IQueryHandler<ListCauseOfLossCodesQuery, IReadOnlyList<CauseOfLossCodeDto>>
{
    public Task<IReadOnlyList<CauseOfLossCodeDto>> Handle(ListCauseOfLossCodesQuery query, CancellationToken cancellationToken) =>
        queries.ListActiveCauseOfLossCodesAsync(query.PerilCategory, cancellationToken);
}

// [S] §10.3 GET /api/reference/claim-statuses: served from the domain state machine.
public sealed record ListClaimStatusesQuery : IQuery<IReadOnlyList<ClaimStatusDto>>;

public sealed class ListClaimStatusesQueryHandler : IQueryHandler<ListClaimStatusesQuery, IReadOnlyList<ClaimStatusDto>>
{
    public Task<IReadOnlyList<ClaimStatusDto>> Handle(ListClaimStatusesQuery query, CancellationToken cancellationToken)
    {
        IReadOnlyList<ClaimStatusDto> statuses = ClaimStatusTransitions.All().Select(p => new ClaimStatusDto(p.Key, p.Value)).ToList();
        return Task.FromResult(statuses);
    }
}

// [S] §6.3 / §3 authority thresholds, exposed so the UI's authority indicator uses the domain's values (decision F-4).
public sealed record ReserveAuthorityThresholdsDto(
    decimal AutoApprovalLimit,
    decimal SupervisorLimit,
    decimal ManagerLimit,
    decimal AggregateClaimLimit);

public sealed record GetReserveAuthorityThresholdsQuery : IQuery<ReserveAuthorityThresholdsDto>;

public sealed class GetReserveAuthorityThresholdsQueryHandler : IQueryHandler<GetReserveAuthorityThresholdsQuery, ReserveAuthorityThresholdsDto>
{
    public Task<ReserveAuthorityThresholdsDto> Handle(GetReserveAuthorityThresholdsQuery query, CancellationToken cancellationToken) =>
        Task.FromResult(new ReserveAuthorityThresholdsDto(
            ReserveAuthority.AutoApprovalLimit.Amount,
            ReserveAuthority.SupervisorLimit.Amount,
            ReserveAuthority.ManagerLimit.Amount,
            ReserveAuthority.AggregateClaimLimit.Amount));
}

// [S] §10.3 GET /api/policies/search?q=.
public sealed record SearchPoliciesQuery(string Q) : IQuery<IReadOnlyList<PolicyDto>>
{
    public const int MaxResults = 20;
}

public sealed class SearchPoliciesQueryValidator : AbstractValidator<SearchPoliciesQuery>
{
    public SearchPoliciesQueryValidator() =>
        RuleFor(q => q.Q)
            .NotEmpty().WithMessage("A search term is required.")
            .Must(q => q is not null && q.Trim().Length >= 2).WithMessage("The search term must be at least 2 characters.")
            .MaximumLength(100);
}

public sealed class SearchPoliciesQueryHandler(IReferenceDataQueries queries) : IQueryHandler<SearchPoliciesQuery, IReadOnlyList<PolicyDto>>
{
    public Task<IReadOnlyList<PolicyDto>> Handle(SearchPoliciesQuery query, CancellationToken cancellationToken) =>
        queries.SearchPoliciesAsync(query.Q.Trim(), SearchPoliciesQuery.MaxResults, cancellationToken);
}

// Decision P3-7: handler dropdown backed by the mock user store.
public sealed record ListHandlersQuery : IQuery<IReadOnlyList<HandlerDto>>;

public sealed class ListHandlersQueryHandler(IUserDirectory userDirectory, ICurrentUser currentUser) : IQueryHandler<ListHandlersQuery, IReadOnlyList<HandlerDto>>
{
    public async Task<IReadOnlyList<HandlerDto>> Handle(ListHandlersQuery query, CancellationToken cancellationToken)
    {
        var users = await userDirectory.ListAsync(currentUser.RequireOrganisationId(), cancellationToken);
        return users.OrderBy(u => u.DisplayName, StringComparer.OrdinalIgnoreCase).Select(u => new HandlerDto(u.UserId, u.DisplayName, u.Role)).ToList();
    }
}
