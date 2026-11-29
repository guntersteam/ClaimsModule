namespace ClaimsModule.Persistence.Sequences;

public sealed class ClaimNumberSequence
{
    public Guid OrganisationId { get; private set; }

    public int Year { get; private set; }

    public long LastValue { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }
}
