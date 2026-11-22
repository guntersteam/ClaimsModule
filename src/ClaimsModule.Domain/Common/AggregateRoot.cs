namespace ClaimsModule.Domain.Common;

/// <summary>
/// Root of a consistency boundary. Collects domain events and tracks whether the aggregate changed,
/// so that a change to a child entity (or a related activity) still bumps the root's concurrency token.
/// </summary>
public abstract class AggregateRoot : Entity, IHasDomainEvents
{
    private readonly List<IDomainEvent> _domainEvents = [];

    protected AggregateRoot(Guid id)
        : base(id)
    {
    }

    /// <summary>Used by EF Core materialisation only.</summary>
    protected AggregateRoot()
    {
    }

    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    /// <summary>
    /// True when the aggregate changed since it was loaded or last saved. The persistence layer uses it to
    /// update the root row (UpdatedAt, RowVer) even when only child rows changed.
    /// </summary>
    public bool HasUnsavedChanges { get; private set; }

    public IReadOnlyCollection<IDomainEvent> DequeueDomainEvents()
    {
        var events = _domainEvents.ToArray();
        _domainEvents.Clear();
        return events;
    }

    public void AcceptChanges() => HasUnsavedChanges = false;

    protected void Raise(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        _domainEvents.Add(domainEvent);
        MarkChanged();
    }

    protected void MarkChanged() => HasUnsavedChanges = true;
}
