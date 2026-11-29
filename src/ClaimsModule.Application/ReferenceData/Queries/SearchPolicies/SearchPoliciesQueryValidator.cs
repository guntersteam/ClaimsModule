using FluentValidation;

namespace ClaimsModule.Application.ReferenceData.Queries.SearchPolicies;

public sealed class SearchPoliciesQueryValidator : AbstractValidator<SearchPoliciesQuery>
{
    public SearchPoliciesQueryValidator() =>
        RuleFor(q => q.Q)
            .NotEmpty().WithMessage("A search term is required.")
            .Must(q => q is not null && q.Trim().Length >= 2).WithMessage("The search term must be at least 2 characters.")
            .MaximumLength(100);
}
