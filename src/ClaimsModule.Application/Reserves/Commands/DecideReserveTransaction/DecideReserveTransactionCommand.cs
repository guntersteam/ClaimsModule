using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Reserves.Dtos;

namespace ClaimsModule.Application.Reserves.Commands.DecideReserveTransaction;

public sealed record DecideReserveTransactionCommand(Guid ClaimId, Guid TransactionId, ReserveDecision Decision, string? Reason)
    : ICommand<ReserveTransactionDto>;
