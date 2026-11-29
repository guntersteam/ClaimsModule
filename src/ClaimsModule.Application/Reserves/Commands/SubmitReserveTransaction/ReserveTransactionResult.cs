using ClaimsModule.Application.Reserves.Dtos;

namespace ClaimsModule.Application.Reserves.Commands.SubmitReserveTransaction;

public sealed record ReserveTransactionResult(ReserveTransactionDto Transaction, IReadOnlyList<WarningDto> Warnings);
