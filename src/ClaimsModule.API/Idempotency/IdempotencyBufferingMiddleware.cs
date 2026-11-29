namespace ClaimsModule.API.Idempotency;

// Buffers the body of write requests that carry an Idempotency-Key, so the request hash can include it.
public sealed class IdempotencyBufferingMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        if (IdempotencyHeaders.Applies(context.Request))
        {
            context.Request.EnableBuffering();
        }

        return next(context);
    }
}
