using System.Globalization;
using ClaimsModule.Domain.Policies;
using ClaimsModule.Domain.ReferenceData;

namespace ClaimsModule.Domain.Claims.Services;

public sealed class ClaimValidator
{
    public IReadOnlyList<ValidationFinding> Evaluate(Claim claim, Policy? policy, CauseOfLossCode? causeOfLoss, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(claim);

        if (policy is not null && policy.Id != claim.Policy?.PolicyId)
        {
            throw new ArgumentException("The supplied policy is not the one linked to the claim.", nameof(policy));
        }

        var findings = new List<ValidationFinding>();
        var loss = claim.LossEvent;

        if (loss.LossDate > now)
        {
            findings.Add(ClaimRules.LossDateInFuture);
        }

        if (loss.LossDescription.Length < LossEvent.MinDescriptionLength)
        {
            findings.Add(ClaimRules.LossDescriptionTooShort);
        }

        if (causeOfLoss is null || !causeOfLoss.IsActive || !string.Equals(causeOfLoss.Code, loss.CauseOfLossCode, StringComparison.OrdinalIgnoreCase))
        {
            findings.Add(ClaimRules.CauseOfLossInvalid);
        }

        if (!claim.HasActiveClaimant)
        {
            findings.Add(ClaimRules.ClaimantRequired);
        }

        if (policy is null)
        {
            findings.Add(ClaimRules.NoPolicyLinked);
        }
        else if (!policy.Period.Covers(loss.LossDate))
        {
            // The fingerprint ties an acknowledgement to the inputs it was given for (loss date + linked policy).
            findings.Add(ClaimRules.LossDateOutsidePolicyPeriod.For(
                string.Create(CultureInfo.InvariantCulture, $"{policy.Id:N}|{loss.LossDate:O}")));
        }

        if (claim.RiskObjects.Count == 0)
        {
            findings.Add(ClaimRules.NoRiskObjects);
        }

        return findings;
    }
}
