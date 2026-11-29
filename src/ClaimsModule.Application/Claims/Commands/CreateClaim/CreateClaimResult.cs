using ClaimsModule.Application.Claims.Dtos;
using ClaimsModule.Application.Reserves.Dtos;
using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Application.Claims.Commands.CreateClaim;

public sealed record CreateClaimResult(
    Guid ClaimId,
    string ClaimNumber,
    ClaimStatus Status,
    IReadOnlyList<ValidationIssueDto> ValidationIssues,
    IReadOnlyList<WarningDto> ReserveWarnings,
    ReserveTransactionDto? InitialReserve);
