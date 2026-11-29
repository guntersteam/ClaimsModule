using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Reserves.Events;
using MediatR;

namespace ClaimsModule.Application.DomainEvents;

// After commit, an approved (or retried) reserve change is handed to the GL posting job.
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
