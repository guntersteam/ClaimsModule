namespace ClaimsModule.Domain.Common;

/// <summary>A single violated business rule. <paramref name="Field"/> is the key used in the 422 error body.</summary>
public sealed record DomainError(string Code, string Field, string Message);

/// <summary>Raised when an operation would break a business rule or invariant (mapped to HTTP 422).</summary>
public class DomainException : Exception
{
    public DomainException(string code, string field, string message)
        : this([new DomainError(code, field, message)])
    {
    }

    public DomainException(IReadOnlyList<DomainError> errors)
        : base(errors is { Count: > 0 } ? errors[0].Message : "A business rule was violated.")
    {
        if (errors is not { Count: > 0 })
        {
            throw new ArgumentException("At least one error is required.", nameof(errors));
        }

        Errors = errors;
    }

    public IReadOnlyList<DomainError> Errors { get; }

    public string Code => Errors[0].Code;
}

/// <summary>Raised when a child entity addressed through its aggregate does not exist (mapped to HTTP 404).</summary>
public sealed class DomainEntityNotFoundException(string entityName, object key)
    : Exception($"{entityName} '{key}' was not found.")
{
    public string EntityName { get; } = entityName;

    public object Key { get; } = key;
}
