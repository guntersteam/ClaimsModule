namespace ClaimsModule.Persistence.Idempotency;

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
