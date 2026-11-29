namespace ClaimsModule.Application.Claims.Abstractions;

public sealed record StalePosting(Guid ReserveTransactionId, Guid ClaimId, string IdempotencyKey, DateTimeOffset ApprovedAt);
