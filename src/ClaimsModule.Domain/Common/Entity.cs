namespace ClaimsModule.Domain.Common;

/// <summary>Base type for objects defined by identity rather than by their attribute values.</summary>
public abstract class Entity
{
    protected Entity(Guid id)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Entity id must not be empty.", nameof(id));
        }

        Id = id;
    }

    /// <summary>Used by EF Core materialisation only.</summary>
    protected Entity()
    {
    }

    public Guid Id { get; private init; }

    public override bool Equals(object? obj) =>
        obj is Entity other && other.GetType() == GetType() && Id != Guid.Empty && other.Id == Id;

    public override int GetHashCode() => HashCode.Combine(GetType(), Id);
}
