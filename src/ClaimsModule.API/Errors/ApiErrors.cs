using System.Diagnostics;
using ClaimsModule.Application.Common;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace ClaimsModule.API.Errors;

public sealed class IdempotencyRequestInProgressException()
    : Exception("A request with the same Idempotency-Key is still being processed.");

// Maps exceptions to the [S] §10.4 error contract: { type, title, status, errors { field: [messages] } }.
public static class ApiProblems
{
    public const string ContentType = "application/problem+json";

    public static ProblemDetails From(Exception exception) => exception switch
    {
        RequestValidationException validation => Validation(validation.Errors),
        ClaimStatusTransitionException transition => WithExtension(
            BusinessRule(transition), "validNextStatuses", transition.ValidNextStatuses.Select(s => s.ToString()).ToArray()),
        DomainException domain => BusinessRule(domain),
        DomainAuthorizationException or ForbiddenAccessException => Problem(StatusCodes.Status403Forbidden, "Forbidden", exception.Message),
        NotFoundException or DomainEntityNotFoundException => Problem(StatusCodes.Status404NotFound, "NotFound", exception.Message),
        ConcurrencyConflictException => Problem(StatusCodes.Status409Conflict, "ConcurrencyConflict", exception.Message),
        IdempotencyRequestInProgressException => Problem(StatusCodes.Status409Conflict, "IdempotencyConflict", exception.Message),
        BadHttpRequestException bad => Problem(bad.StatusCode, "BadRequest", "The request is malformed."),
        _ => Problem(StatusCodes.Status500InternalServerError, "ServerError", "An unexpected error occurred."),
    };

    public static ProblemDetails Validation(IReadOnlyDictionary<string, string[]> errors) =>
        WithExtension(
            new ProblemDetails { Type = "ValidationError", Title = "One or more validation errors occurred.", Status = StatusCodes.Status422UnprocessableEntity },
            "errors",
            errors);

    private static ProblemDetails BusinessRule(DomainException exception) =>
        WithExtension(
            WithExtension(
                new ProblemDetails { Type = "BusinessRuleViolation", Title = "One or more business rules were violated.", Status = StatusCodes.Status422UnprocessableEntity },
                "errors",
                exception.Errors.GroupBy(e => e.Field).ToDictionary(g => g.Key, g => g.Select(e => e.Message).ToArray())),
            "ruleCodes",
            exception.Errors.Select(e => e.Code).Distinct().ToArray());

    private static ProblemDetails Problem(int status, string type, string title) => new() { Type = type, Title = title, Status = status };

    private static ProblemDetails WithExtension(ProblemDetails problem, string key, object value)
    {
        problem.Extensions[key] = value;
        return problem;
    }
}

public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = ApiProblems.From(exception);
        if (problem.Status >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Unhandled exception for {Method} {Path}.", httpContext.Request.Method, httpContext.Request.Path);
        }

        problem.Extensions["traceId"] = Activity.Current?.Id ?? httpContext.TraceIdentifier;
        httpContext.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        await httpContext.Response.WriteAsJsonAsync(problem, (System.Text.Json.JsonSerializerOptions?)null, ApiProblems.ContentType, cancellationToken);
        return true;
    }
}
