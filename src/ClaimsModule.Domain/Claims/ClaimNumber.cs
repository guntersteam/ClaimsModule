namespace ClaimsModule.Domain.Claims;

/// <summary>Claim number in the format CLM-{YYYY}-{7-digit zero-padded sequence}, unique per organisation (§5.3, BR-C-04).</summary>
public sealed record ClaimNumber(string Value);
