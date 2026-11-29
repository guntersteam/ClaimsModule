using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Application.Claims.Dtos;

public sealed record ClaimStatusResult(Guid ClaimId, ClaimStatus Status, IReadOnlyList<ClaimStatus> ValidNextStatuses, Guid? AssignedHandlerId);
