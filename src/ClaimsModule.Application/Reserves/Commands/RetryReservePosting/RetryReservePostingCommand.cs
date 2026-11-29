using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Reserves.Dtos;

namespace ClaimsModule.Application.Reserves.Commands.RetryReservePosting;

// Any role may retry, and only Failed postings (decision P3-5).
public sealed record RetryReservePostingCommand(Guid ClaimId, Guid TransactionId) : ICommand<ReserveTransactionDto>;
