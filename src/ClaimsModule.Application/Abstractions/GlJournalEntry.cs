namespace ClaimsModule.Application.Abstractions;

public sealed record GlJournalEntry(
    Guid OrganisationId,
    Guid ClaimId,
    Guid ReserveTransactionId,
    string IdempotencyKey,
    string DebitAccount,
    string CreditAccount,
    decimal Amount);
