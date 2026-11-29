using ClaimsModule.Domain.Claims;

namespace ClaimsModule.API.Contracts.Claims;

public sealed record ChangeClaimStatusRequest(ClaimStatus TargetStatus, string? Reason, bool AcknowledgeOpenReserves = false);
