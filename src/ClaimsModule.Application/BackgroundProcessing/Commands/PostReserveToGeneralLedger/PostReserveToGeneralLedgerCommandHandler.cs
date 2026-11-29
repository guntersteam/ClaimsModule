using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Common;
using ClaimsModule.Domain.Reserves;
using Microsoft.Extensions.Logging;

namespace ClaimsModule.Application.BackgroundProcessing.Commands.PostReserveToGeneralLedger;

public sealed class PostReserveToGeneralLedgerCommandHandler(
    IReserveComponentRepository components,
    ICurrentUser currentUser,
    IGeneralLedger generalLedger,
    TimeProvider timeProvider,
    IUnitOfWork unitOfWork,
    ILogger<PostReserveToGeneralLedgerCommandHandler> logger) : ICommandHandler<PostReserveToGeneralLedgerCommand, bool>
{
    public async Task<bool> Handle(PostReserveToGeneralLedgerCommand command, CancellationToken cancellationToken)
    {
        var component = await GlPostingTarget.LoadAsync(components, command.ReserveTransactionId, command.ClaimId, command.IdempotencyKey, cancellationToken);
        var transaction = component.GetTransaction(command.ReserveTransactionId);

        if (transaction.PostingStatus == PostingStatus.Posted)
        {
            logger.LogInformation("GL posting {IdempotencyKey} already posted; nothing to do.", command.IdempotencyKey);
            return false;
        }

        await generalLedger.PostAsync(
            new GlJournalEntry(
                currentUser.RequireOrganisationId(),
                component.ClaimId,
                transaction.Id,
                transaction.IdempotencyKey.Value,
                GeneralLedgerAccounts.Debit,
                GeneralLedgerAccounts.Credit,
                transaction.Amount.Amount),
            cancellationToken);

        component.MarkPosted(transaction.Id, command.JobId, timeProvider.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}
