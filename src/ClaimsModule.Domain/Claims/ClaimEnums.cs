namespace ClaimsModule.Domain.Claims;

public enum ClaimStatus
{
    Draft,
    Open,
    UnderInvestigation,
    PendingPayment,
    Closed,
    Reopened,
    Withdrawn,
}

public enum ClaimSeverity
{
    Catastrophic,
    Critical,
    Standard,
    Minor,
}

public enum PartyRole
{
    Claimant,
    Insured,
    ThirdParty,
    Witness,
    Attorney,
}

public enum PartyType
{
    Person,
    Company,
}

public enum AssetType
{
    Vehicle,
    Property,
    Person,
    Equipment,
    Other,
}

public enum ValidationSeverity
{
    Warning,
    Critical,
}
