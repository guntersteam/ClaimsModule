using System.Text.Json;
using System.Text.Json.Serialization;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Auditing;

namespace ClaimsModule.Persistence.Services;

// Single write path to ClaimAuditLogs (spec §14.2). The entry joins the current unit of work, so it commits
// atomically with the change it describes.
internal sealed class AuditLogService(
    ClaimsDbContext context,
    ICorrelationContext correlation,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IAuditLogService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public void Append(AuditRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        context.AuditLogEntries.Add(AuditLogEntry.Create(
            record.OrganisationId,
            record.ClaimId,
            record.EventType,
            record.Description,
            Serialize(record.OldValue),
            Serialize(record.NewValue),
            record.RelatedEntityId,
            record.RelatedEntityType,
            correlation.CorrelationId,
            record.OccurredAt ?? timeProvider.GetUtcNow(),
            record.ActorUserId ?? currentUser.UserId));
    }

    private static string? Serialize(object? value) => value is null ? null : JsonSerializer.Serialize(value, JsonOptions);
}
