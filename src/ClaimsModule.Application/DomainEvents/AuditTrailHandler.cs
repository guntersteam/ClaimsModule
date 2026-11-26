using System.Globalization;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.BackgroundProcessing;
using ClaimsModule.Domain.Auditing;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Events;
using ClaimsModule.Domain.Documents;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Events;
using MediatR;

namespace ClaimsModule.Application.DomainEvents;

// BR-A-02 / [S] §14.1: one audit entry per domain event, written before commit so it is atomic with the change.
public sealed class AuditTrailHandler(IAuditLogService auditLog) :
    INotificationHandler<DomainEventNotification<ClaimCreated>>,
    INotificationHandler<DomainEventNotification<ClaimStatusChanged>>,
    INotificationHandler<DomainEventNotification<ClaimClosed>>,
    INotificationHandler<DomainEventNotification<ClaimReopened>>,
    INotificationHandler<DomainEventNotification<ClaimPartyAdded>>,
    INotificationHandler<DomainEventNotification<ClaimPartyRemoved>>,
    INotificationHandler<DomainEventNotification<ValidationIssueRaised>>,
    INotificationHandler<DomainEventNotification<ValidationIssueAcknowledged>>,
    INotificationHandler<DomainEventNotification<ClaimHandlerAssigned>>,
    INotificationHandler<DomainEventNotification<ClaimPolicyLinked>>,
    INotificationHandler<DomainEventNotification<ClaimNotesUpdated>>,
    INotificationHandler<DomainEventNotification<ReserveLimitOverrideGranted>>,
    INotificationHandler<DomainEventNotification<ReserveTransactionSubmitted>>,
    INotificationHandler<DomainEventNotification<ReserveTransactionAutoApproved>>,
    INotificationHandler<DomainEventNotification<ReserveTransactionApproved>>,
    INotificationHandler<DomainEventNotification<ReserveTransactionRejected>>,
    INotificationHandler<DomainEventNotification<ReserveTransactionRetracted>>,
    INotificationHandler<DomainEventNotification<ReserveTransactionPosted>>,
    INotificationHandler<DomainEventNotification<ReserveTransactionPostingFailed>>,
    INotificationHandler<DomainEventNotification<ReserveTransactionPostingRetried>>,
    INotificationHandler<DomainEventNotification<ClaimDocumentUploaded>>
{
    private const string ReserveEntity = nameof(ReserveTransaction);

    public Task Handle(DomainEventNotification<ClaimCreated> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return Append(e, AuditEventType.ClaimCreated, $"Claim {e.ClaimNumber} created via FNOL.", newValue: new
        {
            e.ClaimNumber, Status = nameof(ClaimStatus.Draft), e.PolicyId, e.CauseOfLossCode, e.LossDate, e.PartyCount, e.RiskObjectCount,
        });
    }

    public Task Handle(DomainEventNotification<ClaimStatusChanged> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return Append(e, AuditEventType.StatusChanged, $"Status changed from {e.From} to {e.To}.",
            oldValue: new { Status = e.From.ToString() }, newValue: new { Status = e.To.ToString(), e.Reason, e.AssignedHandlerId });
    }

    public Task Handle(DomainEventNotification<ClaimClosed> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return Append(e, AuditEventType.ClaimClosed, "Claim closed.", newValue: new { e.ClosureReason, e.AcknowledgedOpenReserves });
    }

    public Task Handle(DomainEventNotification<ClaimReopened> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return Append(e, AuditEventType.ClaimReopened, "Claim reopened.", newValue: new { e.ReopenReason });
    }

    public Task Handle(DomainEventNotification<ClaimPartyAdded> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return Append(e, AuditEventType.PartyAdded, $"{e.Role} party '{e.DisplayName}' added.",
            newValue: new { Role = e.Role.ToString(), e.DisplayName, IsActive = true }, relatedEntityId: e.PartyId, relatedEntityType: nameof(ClaimParty));
    }

    public Task Handle(DomainEventNotification<ClaimPartyRemoved> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return Append(e, AuditEventType.PartyRemoved, $"{e.Role} party '{e.DisplayName}' removed.",
            oldValue: new { IsActive = true }, newValue: new { IsActive = false }, relatedEntityId: e.PartyId, relatedEntityType: nameof(ClaimParty));
    }

    public Task Handle(DomainEventNotification<ValidationIssueRaised> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return Append(e, AuditEventType.ValidationIssueAdded, $"{e.Severity} validation issue {e.RuleCode}: {e.Message}",
            newValue: new { e.RuleCode, Severity = e.Severity.ToString(), e.Field, e.Message }, relatedEntityId: e.IssueId, relatedEntityType: nameof(ValidationIssue));
    }

    public Task Handle(DomainEventNotification<ValidationIssueAcknowledged> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return Append(e, AuditEventType.ValidationIssueAcknowledged, $"Warning {e.RuleCode} acknowledged: {e.Message}",
            oldValue: new { Acknowledged = false },
            newValue: new { Acknowledged = true, AcknowledgedByUserId = e.ActorUserId, AcknowledgedAt = e.OccurredAt },
            relatedEntityId: e.IssueId, relatedEntityType: nameof(ValidationIssue));
    }

    public Task Handle(DomainEventNotification<ClaimHandlerAssigned> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return Append(e, AuditEventType.HandlerAssigned, $"Handler '{e.HandlerName}' assigned.",
            oldValue: e.PreviousHandlerId is null ? null : new { HandlerId = e.PreviousHandlerId, HandlerName = e.PreviousHandlerName },
            newValue: new { e.HandlerId, e.HandlerName });
    }

    public Task Handle(DomainEventNotification<ClaimPolicyLinked> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return Append(e, AuditEventType.PolicyLinked, $"Policy {e.Policy.PolicyNumber} linked.",
            oldValue: e.PreviousPolicy, newValue: e.Policy, relatedEntityId: e.Policy.PolicyId, relatedEntityType: "Policy");
    }

    public Task Handle(DomainEventNotification<ClaimNotesUpdated> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return Append(e, AuditEventType.NotesUpdated, "Claim notes updated.", oldValue: new { Notes = e.PreviousNotes }, newValue: new { e.Notes });
    }

    public Task Handle(DomainEventNotification<ReserveLimitOverrideGranted> notification, CancellationToken cancellationToken) =>
        Append(notification.DomainEvent, AuditEventType.ReserveLimitOverrideGranted, "Aggregate reserve limit override granted.",
            oldValue: new { ReserveLimitOverride = false }, newValue: new { ReserveLimitOverride = true });

    public Task Handle(DomainEventNotification<ReserveTransactionSubmitted> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return AppendReserve(e, AuditEventType.ReserveCreated,
            $"{e.TransactionType} of {e.Component} reserve submitted: delta {Format(e.Delta.Amount)} (approval: {e.RequiredAuthority}).",
            newValue: new
            {
                Component = e.Component.ToString(), TransactionType = e.TransactionType.ToString(), Delta = e.Delta.Amount,
                RequiredAuthority = e.RequiredAuthority.ToString(), ApprovalStatus = e.ApprovalStatus.ToString(), e.ChangeReason,
            });
    }

    public Task Handle(DomainEventNotification<ReserveTransactionAutoApproved> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return AppendReserve(e, AuditEventType.ReserveAutoApproved, $"{e.Component} reserve change of {Format(e.Delta.Amount)} auto-approved (≤ $10,000).",
            oldValue: new { Balance = e.PreviousBalance.Amount },
            newValue: new { Balance = e.NewBalance.Amount, ApprovalStatus = nameof(ApprovalStatus.AutoApproved), e.IdempotencyKey });
    }

    public Task Handle(DomainEventNotification<ReserveTransactionApproved> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return AppendReserve(e, AuditEventType.ReserveApproved, $"{e.Component} reserve change of {Format(e.Delta.Amount)} approved.",
            oldValue: new { Balance = e.PreviousBalance.Amount, ApprovalStatus = nameof(ApprovalStatus.PendingApproval) },
            newValue: new { Balance = e.NewBalance.Amount, ApprovalStatus = nameof(ApprovalStatus.Approved), e.IdempotencyKey });
    }

    public Task Handle(DomainEventNotification<ReserveTransactionRejected> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return AppendReserve(e, AuditEventType.ReserveRejected, $"{e.Component} reserve change of {Format(e.Delta.Amount)} rejected.",
            oldValue: new { ApprovalStatus = nameof(ApprovalStatus.PendingApproval), e.RejectionReason },
            newValue: new { ApprovalStatus = nameof(ApprovalStatus.Rejected) });
    }

    public Task Handle(DomainEventNotification<ReserveTransactionRetracted> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return AppendReserve(e, AuditEventType.ReserveRetracted, $"{e.Component} reserve change of {Format(e.Delta.Amount)} retracted by the submitter.",
            oldValue: new { ApprovalStatus = nameof(ApprovalStatus.PendingApproval) }, newValue: new { ApprovalStatus = nameof(ApprovalStatus.Cancelled) });
    }

    public Task Handle(DomainEventNotification<ReserveTransactionPosted> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return AppendReserve(e, AuditEventType.GlPostingSimulated,
            $"Simulated GL journal: DR {GeneralLedgerAccounts.Debit} / CR {GeneralLedgerAccounts.Credit}, Amount = {Format(e.Delta.Amount)}.",
            newValue: new
            {
                Debit = GeneralLedgerAccounts.Debit, Credit = GeneralLedgerAccounts.Credit, Amount = e.Delta.Amount,
                Component = e.Component.ToString(), e.IdempotencyKey, e.JobId, PostingStatus = nameof(PostingStatus.Posted),
            });
    }

    public Task Handle(DomainEventNotification<ReserveTransactionPostingFailed> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return AppendReserve(e, AuditEventType.GlPostingFailed, $"Simulated GL posting failed after all retries: {e.FailureReason}",
            newValue: new { e.FailureReason, e.IdempotencyKey, e.JobId, PostingStatus = nameof(PostingStatus.Failed) });
    }

    public Task Handle(DomainEventNotification<ReserveTransactionPostingRetried> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return AppendReserve(e, AuditEventType.GlPostingRetried, "Failed GL posting retried.",
            oldValue: new { PostingStatus = nameof(PostingStatus.Failed), e.PreviousFailureReason },
            newValue: new { PostingStatus = nameof(PostingStatus.Pending), RetriedByUserId = e.ActorUserId, e.IdempotencyKey });
    }

    public Task Handle(DomainEventNotification<ClaimDocumentUploaded> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        return Append(e, AuditEventType.DocumentUploaded, $"Document '{e.DocumentName}' ({e.DocumentType}) uploaded.",
            newValue: new { e.DocumentName, DocumentType = e.DocumentType.ToString(), e.FileSizeBytes }, relatedEntityId: e.DocumentId, relatedEntityType: nameof(ClaimDocument));
    }

    private static string Format(decimal amount) => amount.ToString("#,##0.00##", CultureInfo.InvariantCulture);

    private Task AppendReserve(ReserveDomainEvent e, string eventType, string description, object? oldValue = null, object? newValue = null) =>
        Append(e, eventType, description, oldValue, newValue, e.ReserveTransactionId, ReserveEntity);

    private Task Append(
        ClaimDomainEvent e,
        string eventType,
        string description,
        object? oldValue = null,
        object? newValue = null,
        Guid? relatedEntityId = null,
        string? relatedEntityType = null)
    {
        auditLog.Append(new AuditRecord(
            e.OrganisationId, e.ClaimId, eventType, description, oldValue, newValue, relatedEntityId, relatedEntityType, e.ActorUserId, e.OccurredAt));
        return Task.CompletedTask;
    }
}

// [S] §6.5 / §12.1: after commit, an approved (or retried) reserve change is handed to the GL posting job.
public sealed class GlPostingTrigger(IGlPostingScheduler scheduler) :
    INotificationHandler<CommittedDomainEventNotification<ReserveTransactionAutoApproved>>,
    INotificationHandler<CommittedDomainEventNotification<ReserveTransactionApproved>>,
    INotificationHandler<CommittedDomainEventNotification<ReserveTransactionPostingRetried>>
{
    public Task Handle(CommittedDomainEventNotification<ReserveTransactionAutoApproved> notification, CancellationToken cancellationToken) => Schedule(notification.DomainEvent);

    public Task Handle(CommittedDomainEventNotification<ReserveTransactionApproved> notification, CancellationToken cancellationToken) => Schedule(notification.DomainEvent);

    public Task Handle(CommittedDomainEventNotification<ReserveTransactionPostingRetried> notification, CancellationToken cancellationToken) => Schedule(notification.DomainEvent);

    private Task Schedule(IGlPostingRequired e)
    {
        scheduler.SchedulePosting(new GlPostingRequest(e.OrganisationId, e.ReserveTransactionId, e.ClaimId, e.IdempotencyKey));
        return Task.CompletedTask;
    }
}
