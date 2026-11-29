using ClaimsModule.Application.Abstractions;

namespace ClaimsModule.API.ExecutionContext;

public sealed class HttpCorrelationContext(IHttpContextAccessor httpContextAccessor) : ICorrelationContext
{
    public const string HeaderName = "X-Correlation-ID";

    private Guid? _correlationId;

    public Guid CorrelationId => _correlationId ??= Resolve();

    private Guid Resolve()
    {
        var header = httpContextAccessor.HttpContext?.Request.Headers[HeaderName].ToString();
        return Guid.TryParse(header, out var id) && id != Guid.Empty ? id : Guid.NewGuid();
    }
}
