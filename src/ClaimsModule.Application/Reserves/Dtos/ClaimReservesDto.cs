namespace ClaimsModule.Application.Reserves.Dtos;

public sealed record ClaimReservesDto(
    IReadOnlyList<ReserveComponentSummaryDto> Components,
    IReadOnlyList<ReserveTransactionDto> Transactions,
    decimal NetTotal);
