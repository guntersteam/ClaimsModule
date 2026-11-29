namespace ClaimsModule.Application.Abstractions;

// Stand-in for the external General Ledger ([S] §6.5 "simulates what in production would be a real double-entry
// accounting transaction"). Implementations must treat the idempotency key as the de-duplication key.
public interface IGeneralLedger
{
    Task PostAsync(GlJournalEntry entry, CancellationToken cancellationToken = default);
}
