namespace ClaimsModule.Application.Abstractions;

public interface IAuditLogService
{
    void Append(AuditRecord record);
}
