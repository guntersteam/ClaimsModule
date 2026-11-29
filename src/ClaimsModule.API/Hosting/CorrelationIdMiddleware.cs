using ClaimsModule.API.ExecutionContext;

namespace ClaimsModule.API.Hosting;

public sealed class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.RequestServices.GetRequiredService<HttpCorrelationContext>().CorrelationId;
        context.Response.Headers[HttpCorrelationContext.HeaderName] = correlationId.ToString();

        using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
        {
            await next(context);
        }
    }
}
