using ClaimsModule.Domain.Reserves;

namespace ClaimsModule.Application.Reserves.Dtos;

public sealed record ReserveComponentSummaryDto(
    Guid ReserveComponentId,
    ReserveComponentType Component,
    ReserveComponentStatus Status,
    decimal CurrentBalance,
    decimal PendingAmount);
