using ClaimsModule.Application.Common;
using ClaimsModule.Domain.Reserves;

namespace ClaimsModule.Application.BackgroundProcessing;

internal static class GlPostingTarget
{
    public static async Task<ReserveComponent> LoadAsync(
        IReserveComponentRepository components,
        Guid transactionId,
        Guid claimId,
        string idempotencyKey,
        CancellationToken cancellationToken)
    {
        var component = await components.GetByTransactionIdAsync(transactionId, cancellationToken)
            ?? throw new NotFoundException(nameof(ReserveTransaction), transactionId);

        var transaction = component.GetTransaction(transactionId);
        if (component.ClaimId != claimId || transaction.IdempotencyKey.Value != idempotencyKey)
        {
            throw new InvalidOperationException(
                $"GL posting request does not match reserve transaction {transactionId} (claim or idempotency key mismatch).");
        }

        return component;
    }
}
