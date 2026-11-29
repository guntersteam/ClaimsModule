namespace ClaimsModule.Domain.Common;

public abstract record DomainEvent(DateTimeOffset OccurredAt) : IDomainEvent
{
    public Guid EventId { get; } = SequentialGuid.NewGuid();
}
