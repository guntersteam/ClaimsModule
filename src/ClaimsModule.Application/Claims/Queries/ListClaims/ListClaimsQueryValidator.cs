using ClaimsModule.Application.Common;
using FluentValidation;

namespace ClaimsModule.Application.Claims.Queries.ListClaims;

public sealed class ListClaimsQueryValidator : AbstractValidator<ListClaimsQuery>
{
    public ListClaimsQueryValidator()
    {
        RuleForEach(q => q.Statuses).IsInEnum();
        RuleFor(q => q.LossDateTo).GreaterThanOrEqualTo(q => q.LossDateFrom).When(q => q.LossDateFrom.HasValue && q.LossDateTo.HasValue);
        RuleFor(q => q.Search).MaximumLength(100);
        RuleFor(q => q.CauseOfLossCode).MaximumLength(50);
        RuleFor(q => q.Page).GreaterThan(0).When(q => q.Page.HasValue);
        RuleFor(q => q.PageSize).InclusiveBetween(1, Paging.MaxPageSize).When(q => q.PageSize.HasValue);
    }
}
