namespace ClaimsModule.Application.Common;

/// <summary>Request failed input validation (mapped to HTTP 422 with the §10.4 error body).</summary>
public sealed class RequestValidationException(IReadOnlyDictionary<string, string[]> errors)
    : Exception("One or more validation errors occurred.")
{
    public IReadOnlyDictionary<string, string[]> Errors { get; } = errors;
}

/// <summary>An addressed resource does not exist or is not visible to the caller's organisation (HTTP 404).</summary>
public sealed class NotFoundException(string resourceName, object key)
    : Exception($"{resourceName} '{key}' was not found.")
{
    public string ResourceName { get; } = resourceName;

    public object Key { get; } = key;
}

/// <summary>The caller is not allowed to perform the operation (HTTP 403).</summary>
public sealed class ForbiddenAccessException(string message) : Exception(message);

/// <summary>An aggregate was modified concurrently (optimistic concurrency, HTTP 409).</summary>
public sealed class ConcurrencyConflictException(string message, Exception? innerException = null)
    : Exception(message, innerException);
