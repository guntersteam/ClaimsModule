namespace ClaimsModule.Persistence.Idempotency;

// Persistence-only record of a write request made with an Idempotency-Key header ([S] §10, decision P3-3).
public sealed class IdempotencyRecord
{
    private IdempotencyRecord()
    {
    }

    public IdempotencyRecord(Guid organisationId, string key, string requestHash, int statusCode, string? contentType, string? responseBody, DateTimeOffset createdAt)
    {
        OrganisationId = organisationId;
        Key = key;
        RequestHash = requestHash;
        StatusCode = statusCode;
        ContentType = contentType;
        ResponseBody = responseBody;
        CreatedAt = createdAt;
    }

    public Guid OrganisationId { get; private set; }

    public string Key { get; private set; } = string.Empty;

    public string RequestHash { get; private set; } = string.Empty;

    public int StatusCode { get; private set; }

    public string? ContentType { get; private set; }

    public string? ResponseBody { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
}
