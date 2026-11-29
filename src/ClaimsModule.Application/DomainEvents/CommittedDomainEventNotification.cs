using ClaimsModule.Domain.Common;
using MediatR;

namespace ClaimsModule.Application.DomainEvents;

public sealed record CommittedDomainEventNotification<TEvent>(TEvent DomainEvent) : INotification
    where TEvent : IDomainEvent;
