using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ClaimsModule.API.Errors;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.Options;

namespace ClaimsModule.API.Idempotency;

public static class IdempotencyHeaders
{
    public const string Key = "Idempotency-Key";
    public const string Replayed = "Idempotent-Replayed";
    public const int MaxKeyLength = 200;

    public static bool Applies(HttpRequest request) =>
        (HttpMethods.IsPost(request.Method) || HttpMethods.IsPut(request.Method) || HttpMethods.IsPatch(request.Method) || HttpMethods.IsDelete(request.Method))
        && request.Headers.ContainsKey(Key);
}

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

// [S] §10 "All write operations are idempotent where an Idempotency-Key header is provided" (decision P3-3).
// Lock, lookup, the command and the stored response share one transaction; a key in flight returns 409; only 2xx
// and 4xx responses are stored; the request hash covers method + route + body.
public sealed class IdempotencyFilter(
    IIdempotencyStore store,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IOptions<JsonOptions> jsonOptions) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var request = context.HttpContext.Request;
        if (!IdempotencyHeaders.Applies(request))
        {
            await next();
            return;
        }

        var key = request.Headers[IdempotencyHeaders.Key].ToString().Trim();
        if (key.Length is 0 or > IdempotencyHeaders.MaxKeyLength)
        {
            throw new RequestValidationException(new Dictionary<string, string[]>
            {
                [IdempotencyHeaders.Key] = [$"The Idempotency-Key header must be 1–{IdempotencyHeaders.MaxKeyLength} characters."],
            });
        }

        var organisationId = currentUser.RequireOrganisationId();
        var hash = await HashAsync(request);
        var cancellationToken = context.HttpContext.RequestAborted;
        ActionExecutedContext? executed = null;
        IActionResult? replay = null;

        try
        {
            await unitOfWork.ExecuteInTransactionAsync(
                async ct =>
                {
                    if (!await store.TryLockAsync(organisationId, key, ct))
                    {
                        throw new IdempotencyRequestInProgressException();
                    }

                    var existing = await store.FindAsync(organisationId, key, ct);
                    if (existing is not null)
                    {
                        replay = existing.RequestHash == hash ? ToResult(existing) : throw KeyReused();
                        return true;
                    }

                    executed = await next();
                    if (executed.Exception is { } failure && !executed.ExceptionHandled)
                    {
                        ExceptionDispatchInfo.Capture(failure).Throw();
                    }

                    var response = Capture(executed.Result, hash);
                    if (response.StatusCode is >= 200 and < 300)
                    {
                        store.Add(organisationId, key, response);
                        await unitOfWork.SaveChangesAsync(ct);
                    }

                    return true;
                },
                cancellationToken);
        }
        catch (Exception ex) when (executed is not null)
        {
            var problem = ApiProblems.From(ex);
            if (problem.Status is >= 400 and < 500)
            {
                var body = JsonSerializer.Serialize(problem, jsonOptions.Value.JsonSerializerOptions);
                await store.SaveOutsideTransactionAsync(organisationId, key, new StoredResponse(hash, problem.Status.Value, ApiProblems.ContentType, body), cancellationToken);
            }

            throw;
        }

        if (replay is not null)
        {
            context.HttpContext.Response.Headers[IdempotencyHeaders.Replayed] = "true";
            context.Result = replay;
        }
    }

    private static RequestValidationException KeyReused() =>
        new(new Dictionary<string, string[]>
        {
            [IdempotencyHeaders.Key] = ["This Idempotency-Key was already used with a different request."],
        });

    private static IActionResult ToResult(StoredResponse stored) =>
        stored.Body is null
            ? new StatusCodeResult(stored.StatusCode)
            : new ContentResult { StatusCode = stored.StatusCode, Content = stored.Body, ContentType = stored.ContentType };

    private static async Task<string> HashAsync(HttpRequest request)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        sha.AppendData(Encoding.UTF8.GetBytes($"{request.Method.ToUpperInvariant()}\n{request.Path.Value}\n"));

        request.Body.Position = 0;
        var buffer = new byte[81920];
        int read;
        while ((read = await request.Body.ReadAsync(buffer)) > 0)
        {
            sha.AppendData(buffer, 0, read);
        }

        request.Body.Position = 0;
        return Convert.ToHexString(sha.GetHashAndReset());
    }

    private StoredResponse Capture(IActionResult? result, string hash) => result switch
    {
        ObjectResult { Value: not null } objectResult => new StoredResponse(
            hash,
            objectResult.StatusCode ?? StatusCodes.Status200OK,
            "application/json; charset=utf-8",
            JsonSerializer.Serialize(objectResult.Value, objectResult.Value.GetType(), jsonOptions.Value.JsonSerializerOptions)),
        ObjectResult objectResult => new StoredResponse(hash, objectResult.StatusCode ?? StatusCodes.Status200OK, null, null),
        IStatusCodeActionResult { StatusCode: { } status } => new StoredResponse(hash, status, null, null),
        _ => new StoredResponse(hash, StatusCodes.Status200OK, null, null),
    };
}
