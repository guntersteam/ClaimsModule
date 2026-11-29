namespace ClaimsModule.Domain.Reserves.Events;

// Implemented by the events after which the General Ledger posting job must run (after commit).
public interface IGlPostingRequired
{
    Guid OrganisationId { get; }

    Guid ClaimId { get; }

    Guid ReserveTransactionId { get; }

    string IdempotencyKey { get; }
}
