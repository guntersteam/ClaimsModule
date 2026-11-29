using ClaimsModule.Domain.Reserves;

namespace ClaimsModule.API.Contracts.Reserves;

public sealed record SubmitReserveRequest(ReserveComponentType Component, ReserveTransactionType TransactionType, decimal? Amount, string? ChangeReason);
