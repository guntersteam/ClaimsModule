using ClaimsModule.API.Auth;
using ClaimsModule.Application.Claims;
using ClaimsModule.Application.Common;
using ClaimsModule.Domain.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClaimsModule.API.Controllers;

public sealed record CreateClaimRequest(
    Guid? PolicyId,
    DateTimeOffset LossDate,
    string LossDescription,
    string? LossLocation,
    string CauseOfLossCode,
    decimal? EstimatedLossAmount,
    string? PoliceReportNumber,
    IReadOnlyList<CreateClaimPartyDto>? Parties,
    IReadOnlyList<CreateClaimRiskObjectDto>? RiskObjects,
    InitialReserveDto? InitialReserve,
    string? Notes);

public sealed record ChangeClaimStatusRequest(ClaimStatus TargetStatus, string? Reason, bool AcknowledgeOpenReserves = false);

public sealed record AssignHandlerRequest(Guid HandlerId);

public sealed record LinkPolicyRequest(Guid PolicyId);

public sealed record UpdateNotesRequest(string? Notes);

public sealed record AddPartyRequest(
    PartyRole Role,
    PartyType PartyType,
    string? FirstName,
    string? LastName,
    string? CompanyName,
    string? Email,
    string? Phone,
    string? Notes);

public sealed record ListClaimsRequest(
    [property: FromQuery(Name = "status")] ClaimStatus[]? Status,
    DateTimeOffset? DateFrom,
    DateTimeOffset? DateTo,
    Guid? AssignedHandlerId,
    string? CauseOfLossCode,
    Guid? PolicyId,
    string? Search,
    int? Page,
    int? PageSize);

[ApiController]
[Route("api/claims")]
public sealed class ClaimsController(ISender sender) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<CreateClaimResult>> Create(CreateClaimRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new CreateClaimCommand(
                request.PolicyId, request.LossDate, request.LossDescription, request.LossLocation, request.CauseOfLossCode,
                request.EstimatedLossAmount, request.PoliceReportNumber, request.Parties ?? [], request.RiskObjects ?? [],
                request.InitialReserve, request.Notes),
            cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = result.ClaimId }, result);
    }

    [HttpGet]
    public Task<PagedResult<ClaimSummaryDto>> List([FromQuery] ListClaimsRequest request, CancellationToken cancellationToken) =>
        sender.Send(
            new ListClaimsQuery(
                request.Status, request.DateFrom, request.DateTo, request.AssignedHandlerId, request.CauseOfLossCode,
                request.PolicyId, request.Search, request.Page, request.PageSize),
            cancellationToken);

    [HttpGet("{id:guid}")]
    public Task<ClaimDetailDto> Get(Guid id, CancellationToken cancellationToken) =>
        sender.Send(new GetClaimDetailQuery(id), cancellationToken);

    [HttpPut("{id:guid}/status")]
    public Task<ClaimStatusResult> ChangeStatus(Guid id, ChangeClaimStatusRequest request, CancellationToken cancellationToken) =>
        sender.Send(new ChangeClaimStatusCommand(id, request.TargetStatus, request.Reason, request.AcknowledgeOpenReserves), cancellationToken);

    [HttpPut("{id:guid}/handler")]
    [Authorize(Policy = Policies.SupervisorOrManager)]
    public Task<ClaimStatusResult> AssignHandler(Guid id, AssignHandlerRequest request, CancellationToken cancellationToken) =>
        sender.Send(new AssignClaimHandlerCommand(id, request.HandlerId), cancellationToken);

    [HttpPut("{id:guid}/policy")]
    public Task<IReadOnlyList<ValidationIssueDto>> LinkPolicy(Guid id, LinkPolicyRequest request, CancellationToken cancellationToken) =>
        sender.Send(new LinkClaimPolicyCommand(id, request.PolicyId), cancellationToken);

    [HttpPut("{id:guid}/notes")]
    public async Task<IActionResult> UpdateNotes(Guid id, UpdateNotesRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new UpdateClaimNotesCommand(id, request.Notes), cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/validate")]
    public Task<IReadOnlyList<ValidationIssueDto>> Validate(Guid id, CancellationToken cancellationToken) =>
        sender.Send(new ValidateClaimCommand(id), cancellationToken);

    [HttpPost("{id:guid}/validation-issues/{issueId:guid}/acknowledge")]
    public Task<IReadOnlyList<ValidationIssueDto>> AcknowledgeIssue(Guid id, Guid issueId, CancellationToken cancellationToken) =>
        sender.Send(new AcknowledgeValidationIssueCommand(id, issueId), cancellationToken);

    [HttpPut("{id:guid}/reserve-limit-override")]
    [Authorize(Policy = Policies.Manager)]
    public async Task<IActionResult> GrantReserveLimitOverride(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new GrantReserveLimitOverrideCommand(id), cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:guid}/audit")]
    public Task<PagedResult<AuditEntryDto>> Audit(Guid id, int? page, int? pageSize, CancellationToken cancellationToken) =>
        sender.Send(new ListClaimAuditEntriesQuery(id, page, pageSize), cancellationToken);

    [HttpPost("{id:guid}/parties")]
    public async Task<ActionResult<PartyDto>> AddParty(Guid id, AddPartyRequest request, CancellationToken cancellationToken)
    {
        var party = await sender.Send(
            new AddClaimPartyCommand(id, request.Role, request.PartyType, request.FirstName, request.LastName, request.CompanyName, request.Email, request.Phone, request.Notes),
            cancellationToken);
        return CreatedAtAction(nameof(Get), new { id }, party);
    }

    [HttpDelete("{id:guid}/parties/{partyId:guid}")]
    public async Task<IActionResult> RemoveParty(Guid id, Guid partyId, CancellationToken cancellationToken)
    {
        await sender.Send(new RemoveClaimPartyCommand(id, partyId), cancellationToken);
        return NoContent();
    }
}
