using System.Collections.Concurrent;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Common;
using MediatR;

namespace ClaimsModule.Application.DomainEvents;

/// <summary>Domain event published before commit. Handlers run inside the command's transaction (e.g. audit).</summary>
public sealed record DomainEventNotification<TEvent>(TEvent DomainEvent) : INotification
    where TEvent : IDomainEvent;

/// <summary>Domain event published after commit. Handlers trigger integration side effects (e.g. Hangfire jobs).</summary>
public sealed record CommittedDomainEventNotification<TEvent>(TEvent DomainEvent) : INotification
    where TEvent : IDomainEvent;

/// <summary>Publishes domain events through MediatR, wrapped so that the Domain layer stays free of MediatR.</summary>
public sealed class DomainEventDispatcher(IPublisher publisher) : IDomainEventDispatcher
{
    private static readonly ConcurrentDictionary<(Type Wrapper, Type Event), Type> ClosedTypes = new();

    public Task DispatchAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken = default) =>
        PublishAsync(typeof(DomainEventNotification<>), domainEvents, cancellationToken);

    public Task DispatchCommittedAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken = default) =>
        PublishAsync(typeof(CommittedDomainEventNotification<>), domainEvents, cancellationToken);

    private async Task PublishAsync(Type wrapper, IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvents);
        foreach (var domainEvent in domainEvents)
        {
            var type = ClosedTypes.GetOrAdd((wrapper, domainEvent.GetType()), key => key.Wrapper.MakeGenericType(key.Event));
            var notification = (INotification)Activator.CreateInstance(type, domainEvent)!;
            await publisher.Publish(notification, cancellationToken);
        }
    }
}
