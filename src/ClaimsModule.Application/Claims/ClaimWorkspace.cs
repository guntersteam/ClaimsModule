using ClaimsModule.Application.Common;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Services;
using ClaimsModule.Domain.Policies;
using ClaimsModule.Domain.ReferenceData;
using ClaimsModule.Domain.Reserves;

namespace ClaimsModule.Application.Claims;

// Loads what claim use cases need: the aggregate, its reserve components and the facts the claim validator needs.
public sealed class ClaimWorkspace(
    IClaimRepository claims,
    IReserveComponentRepository reserveComponents,
    IPolicyRepository policies,
    ICauseOfLossCodeRepository causeOfLossCodes,
    ClaimValidator validator)
{
    public async Task<Claim> LoadClaimAsync(Guid claimId, CancellationToken cancellationToken) =>
        await claims.GetByIdAsync(claimId, cancellationToken) ?? throw new NotFoundException(nameof(Claim), claimId);

    public Task<IReadOnlyList<ReserveComponent>> LoadReservesAsync(Guid claimId, CancellationToken cancellationToken) =>
        reserveComponents.ListByClaimAsync(claimId, cancellationToken);

    public async Task<ReservePosition> LoadReservePositionAsync(Claim claim, CancellationToken cancellationToken) =>
        ReservePosition.For(claim.Id, await LoadReservesAsync(claim.Id, cancellationToken));

    public async Task<IReadOnlyList<ValidationFinding>> EvaluateAsync(Claim claim, DateTimeOffset now, CancellationToken cancellationToken)
    {
        Policy? policy = claim.Policy is { } reference ? await policies.GetByIdAsync(reference.PolicyId, cancellationToken) : null;
        var causeOfLoss = await causeOfLossCodes.GetByCodeAsync(claim.LossEvent.CauseOfLossCode, cancellationToken);
        return validator.Evaluate(claim, policy, causeOfLoss, now);
    }
}
