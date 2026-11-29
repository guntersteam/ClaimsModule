namespace ClaimsModule.Domain.Common;

public sealed class DomainEntityNotFoundException(string entityName, object key)
    : Exception($"{entityName} '{key}' was not found.")
{
    public string EntityName { get; } = entityName;

    public object Key { get; } = key;
}
