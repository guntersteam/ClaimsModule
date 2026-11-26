using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Domain.Reserves.Services;

public sealed record ReserveSubmission(
    ReserveComponent Component,
    bool IsNewComponent,
    ReserveTransaction Transaction,
    IReadOnlyList<ValidationFinding> Warnings);

// Reserve operations whose rules span the Claim and all of its reserve components: claim status and linked policy
// (BR-C-06, Q-16) and the $10M aggregate limit with Manager override (BR-R-05). Each operation records activity on
// the claim so the claim's row version guards these rules against concurrent claim transitions (D-07).
public sealed class ReservingService
{
    public ReserveSubmission Submit(
        Claim claim,
        IReadOnlyCollection<ReserveComponent> claimComponents,
        ReserveComponentType componentType,
        ReserveTransactionType transactionType,
        decimal? amount,
        string? changeReason,
        Actor submitter,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(claim);
        EnsureBelongToClaim(claim, claimComponents);
        claim.EnsureAcceptsReserveActivity();

        var component = claimComponents.SingleOrDefault(c => c.Component == componentType);
        var isNew = component is null;
        component ??= ReserveComponent.Open(claim.Id, claim.OrganisationId, componentType);

        var delta = component.CalculateDelta(transactionType, amount);
        var exceedsLimit = NetTotal(claimComponents) + delta > ReserveAuthority.AggregateClaimLimit;

        var transaction = component.Submit(
            transactionType,
            amount,
            changeReason,
            submitter,
            requireManualApproval: exceedsLimit && !claim.ReserveLimitOverride,
            now);

        claim.RecordActivity();

        IReadOnlyList<ValidationFinding> warnings = exceedsLimit ? [ReserveRules.AggregateLimitExceeded] : [];
        return new ReserveSubmission(component, isNew, transaction, warnings);
    }

    public void Approve(Claim claim, IReadOnlyCollection<ReserveComponent> claimComponents, Guid transactionId, Actor approver, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(claim);
        EnsureBelongToClaim(claim, claimComponents);
        claim.EnsureAcceptsReserveActivity();

        var component = FindComponent(claimComponents, transactionId);
        var transaction = component.GetTransaction(transactionId);

        if (transaction.IsPending
            && NetTotal(claimComponents) + transaction.Amount > ReserveAuthority.AggregateClaimLimit
            && !claim.ReserveLimitOverride)
        {
            var rule = ReserveRules.AggregateLimitExceeded;
            throw new DomainException(rule.RuleCode, "ReserveApproval", rule.Message);
        }

        component.Approve(transactionId, approver, now);
        claim.RecordActivity();
    }

    public void Reject(Claim claim, IReadOnlyCollection<ReserveComponent> claimComponents, Guid transactionId, Actor approver, string? reason, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(claim);
        EnsureBelongToClaim(claim, claimComponents);

        FindComponent(claimComponents, transactionId).Reject(transactionId, approver, reason, now);
        claim.RecordActivity();
    }

    public void Retract(Claim claim, IReadOnlyCollection<ReserveComponent> claimComponents, Guid transactionId, Actor actor, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(claim);
        EnsureBelongToClaim(claim, claimComponents);

        FindComponent(claimComponents, transactionId).Retract(transactionId, actor, now);
        claim.RecordActivity();
    }

    private static Money NetTotal(IEnumerable<ReserveComponent> components) => Money.Sum(components.Select(c => c.CurrentAmount));

    private static ReserveComponent FindComponent(IEnumerable<ReserveComponent> components, Guid transactionId) =>
        components.SingleOrDefault(c => c.ContainsTransaction(transactionId))
        ?? throw new DomainEntityNotFoundException(nameof(ReserveTransaction), transactionId);

    private static void EnsureBelongToClaim(Claim claim, IReadOnlyCollection<ReserveComponent> components)
    {
        ArgumentNullException.ThrowIfNull(components);
        if (components.Any(c => c.ClaimId != claim.Id))
        {
            throw new ArgumentException("All reserve components must belong to the claim.", nameof(components));
        }
    }
}
