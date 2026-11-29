using ClaimsModule.Application.Claims.Dtos;
using ClaimsModule.Application.Reserves.Dtos;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Reserves;

namespace ClaimsModule.Application.Claims.Mappings;

public static class ClaimMappings
{
    public static ValidationIssueDto ToDto(this ValidationIssue issue) =>
        new(issue.IssueId, issue.RuleCode, issue.Severity, issue.Field, issue.Message, issue.IsAcknowledged, issue.AcknowledgedAt, issue.AcknowledgedByUserId);

    public static PartyDto ToDto(this ClaimParty party) =>
        new(party.Id, party.Role, party.Name.PartyType, party.Name.FirstName, party.Name.LastName, party.Name.CompanyName,
            party.Name.DisplayName, party.Contact.Email, party.Contact.Phone, party.Notes, party.IsActive);

    public static ReserveTransactionDto ToDto(this ReserveTransaction t, ReserveComponentType component, DateTimeOffset submittedAt) =>
        new(t.Id, t.ReserveComponentId, component, t.ChangeSequence, t.TransactionType, t.Amount.Amount, t.PreviousBalance?.Amount,
            t.NewBalance?.Amount, t.RequiredAuthority, t.ApprovalStatus, t.ChangeReason, t.SubmittedByUserId, submittedAt,
            t.ApprovedByUserId, t.ApprovedAt, t.RejectedByUserId, t.RejectedAt, t.RejectionReason, t.PostingStatus, t.PostingJobId);
}
