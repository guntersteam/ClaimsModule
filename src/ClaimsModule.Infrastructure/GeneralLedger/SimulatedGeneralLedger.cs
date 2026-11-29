using ClaimsModule.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace ClaimsModule.Infrastructure.GeneralLedger;

public sealed class SimulatedGeneralLedger(ILogger<SimulatedGeneralLedger> logger) : IGeneralLedger
{
    public Task PostAsync(GlJournalEntry entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        logger.LogInformation(
            "Simulated GL journal {IdempotencyKey}: DR {Debit} / CR {Credit}, amount {Amount}.",
            entry.IdempotencyKey,
            entry.DebitAccount,
            entry.CreditAccount,
            entry.Amount);
        return Task.CompletedTask;
    }
}
