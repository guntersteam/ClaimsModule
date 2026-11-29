namespace ClaimsModule.Domain.Claims;

public static class ClaimRules
{
    public static readonly ValidationFinding LossDateInFuture =
        new("BR-C-01", ValidationSeverity.Critical, "LossDate", "Loss date cannot be in the future.");

    public static readonly ValidationFinding LossDateOutsidePolicyPeriod =
        new("BR-C-02", ValidationSeverity.Warning, "LossDate", "Loss date is outside the policy effective period.");

    public static readonly ValidationFinding ClaimantRequired =
        new("BR-C-03", ValidationSeverity.Critical, "ClaimParties", "At least one Claimant party is required to open a claim.");

    public static readonly ValidationFinding CauseOfLossInvalid =
        new("BR-C-05", ValidationSeverity.Critical, "CauseOfLossCode", "Cause of loss code is not recognised or is inactive.");

    public static readonly ValidationFinding NoPolicyLinked =
        new("BR-C-06", ValidationSeverity.Warning, "PolicyId", "No policy linked. Policy must be associated before reserves can be set.");

    public static readonly ValidationFinding LossDescriptionTooShort =
        new("BR-C-07", ValidationSeverity.Critical, "LossDescription", "Loss description is required and must be at least 20 characters.");

    public static readonly ValidationFinding NoRiskObjects =
        new("FNOL-W-01", ValidationSeverity.Warning, "RiskObjects", "No risk objects are linked to the claim.");

    public static bool RequiresAcknowledgementToOpen(string ruleCode) => ruleCode == LossDateOutsidePolicyPeriod.RuleCode;
}
