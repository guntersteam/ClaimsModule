using ClaimsModule.API.Auth;
using ClaimsModule.API.Contracts.Claims;
using ClaimsModule.Application.Claims.Commands.AcknowledgeValidationIssue;
using ClaimsModule.Application.Claims.Commands.AddClaimParty;
using ClaimsModule.Application.Claims.Commands.AssignClaimHandler;
using ClaimsModule.Application.Claims.Commands.ChangeClaimStatus;
using ClaimsModule.Application.Claims.Commands.CreateClaim;
using ClaimsModule.Application.Claims.Commands.GrantReserveLimitOverride;
using ClaimsModule.Application.Claims.Commands.LinkClaimPolicy;
using ClaimsModule.Application.Claims.Commands.RemoveClaimParty;
using ClaimsModule.Application.Claims.Commands.UpdateClaimNotes;
using ClaimsModule.Application.Claims.Commands.ValidateClaim;
using ClaimsModule.Application.Claims.Dtos;
using ClaimsModule.Application.Claims.Queries.GetClaimDetail;
using ClaimsModule.Application.Claims.Queries.ListClaimAuditEntries;
using ClaimsModule.Application.Claims.Queries.ListClaims;
using ClaimsModule.Application.Common;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClaimsModule.API.Controllers;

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
