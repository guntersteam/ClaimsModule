namespace ClaimsModule.Application.ReferenceData.Dtos;

public sealed record ReserveAuthorityThresholdsDto(
    decimal AutoApprovalLimit,
    decimal SupervisorLimit,
    decimal ManagerLimit,
    decimal AggregateClaimLimit);
