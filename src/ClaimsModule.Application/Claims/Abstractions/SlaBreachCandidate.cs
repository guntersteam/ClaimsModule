using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Application.Claims.Abstractions;

public sealed record SlaBreachCandidate(Guid ClaimId, string ClaimNumber, ClaimStatus Status, DateTimeOffset LastUpdatedAt);
