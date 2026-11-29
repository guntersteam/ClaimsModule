using ClaimsModule.Application.Abstractions.Messaging;

namespace ClaimsModule.Application.BackgroundProcessing.Commands.PostReserveToGeneralLedger;

// Idempotent: the key and the posting status are checked before any write; a concurrent duplicate loses on the
// component's row version and finds the transaction Posted on retry (BR-R-06).
public sealed record PostReserveToGeneralLedgerCommand(Guid ReserveTransactionId, Guid ClaimId, string IdempotencyKey, string? JobId) : ICommand<bool>;
