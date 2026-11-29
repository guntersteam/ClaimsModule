namespace ClaimsModule.Application.Abstractions;

public sealed record GlPostingRequest(Guid OrganisationId, Guid ReserveTransactionId, Guid ClaimId, string IdempotencyKey);
