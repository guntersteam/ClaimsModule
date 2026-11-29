using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Domain.Reserves;

namespace ClaimsModule.Application.Reserves.Commands.SubmitReserveTransaction;

public sealed record SubmitReserveTransactionCommand(
    Guid ClaimId,
    ReserveComponentType Component,
    ReserveTransactionType TransactionType,
    decimal? Amount,
    string? ChangeReason) : ICommand<ReserveTransactionResult>;
