using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using ClaimsModule.API.Auth;
using ClaimsModule.API.Errors;
using ClaimsModule.API.ExecutionContext;
using ClaimsModule.API.Idempotency;
using ClaimsModule.Infrastructure.BackgroundJobs;
using Hangfire;
using Hangfire.Dashboard;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi.Models;

namespace ClaimsModule.API.Hosting;

public sealed class HangfireDashboardOptions
{
    public const string SectionName = "Hangfire";

    public bool DashboardEnabled { get; init; }

    public string? DashboardUsername { get; init; }

    public string? DashboardPassword { get; init; }
}

// The dashboard is opened by direct browser navigation, so it cannot carry the API's JWT; Basic Auth credentials come
// from configuration / Key Vault (decision P3-6).
public sealed class BasicAuthDashboardFilter(string username, string password) : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var http = context.GetHttpContext();

        if (AuthenticationHeaderValue.TryParse(http.Request.Headers.Authorization, out var header)
            && string.Equals(header.Scheme, "Basic", StringComparison.OrdinalIgnoreCase)
            && header.Parameter is { } parameter)
        {
            var credentials = Encoding.UTF8.GetString(Convert.FromBase64String(parameter)).Split(':', 2);
            if (credentials.Length == 2 && FixedEquals(credentials[0], username) && FixedEquals(credentials[1], password))
            {
                return true;
            }
        }

        http.Response.Headers.WWWAuthenticate = "Basic realm=\"Claims Hangfire\"";
        return false;
    }

    private static bool FixedEquals(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));
}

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

// Decision F-1: cross-origin access for the separately hosted SPA (Azure Static Web Apps). Empty = no CORS at all.
public sealed class CorsSettings
{
    public const string SectionName = "Cors";
    public const string PolicyName = "ClaimsSpa";

    public string[] AllowedOrigins { get; init; } = [];

    public string[] NormalisedOrigins() =>
        AllowedOrigins.Where(o => !string.IsNullOrWhiteSpace(o)).Select(o => o.Trim().TrimEnd('/')).ToArray();
}

public static class ApiHosting
{
    public const long MaxUploadRequestBytes = 51L * 1024 * 1024;

    public static IServiceCollection AddClaimsApi(this IServiceCollection services, IConfiguration configuration)
    {
        var origins = (configuration.GetSection(CorsSettings.SectionName).Get<CorsSettings>() ?? new CorsSettings()).NormalisedOrigins();
        if (origins.Length > 0)
        {
            services.AddCors(options => options.AddPolicy(CorsSettings.PolicyName, policy => policy
                .WithOrigins(origins)
                .WithMethods(HttpMethods.Get, HttpMethods.Post, HttpMethods.Put, HttpMethods.Delete)
                .WithHeaders("Authorization", "Content-Type", IdempotencyHeaders.Key, HttpCorrelationContext.HeaderName)
                .WithExposedHeaders(HttpCorrelationContext.HeaderName)));
        }

        services.AddExecutionContext(configuration);
        services.AddClaimsAuthentication(configuration);
        services.AddExceptionHandler<ApiExceptionHandler>();
        services.AddProblemDetails();
        services.AddScoped<IdempotencyFilter>();

        services.AddControllers(options => options.Filters.AddService<IdempotencyFilter>())
            .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
            .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = context =>
            {
                var errors = context.ModelState
                    .Where(entry => entry.Value is { Errors.Count: > 0 })
                    .ToDictionary(entry => entry.Key, entry => entry.Value!.Errors.Select(e => string.IsNullOrEmpty(e.ErrorMessage) ? "The value is invalid." : e.ErrorMessage).ToArray());
                return new ObjectResult(ApiProblems.Validation(errors))
                {
                    StatusCode = StatusCodes.Status422UnprocessableEntity,
                    ContentTypes = { ApiProblems.ContentType },
                };
            });

        services.Configure<HangfireDashboardOptions>(configuration.GetSection(HangfireDashboardOptions.SectionName));

        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo { Title = "Claims Module API", Version = "v1" });
            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "Token from POST /api/auth/mock-login.",
            });
            options.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                [new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } }] = [],
            });
        });

        return services;
    }

    public static WebApplication UseClaimsApi(this WebApplication app)
    {
        app.UseExceptionHandler();

        if ((app.Configuration.GetSection(CorsSettings.SectionName).Get<CorsSettings>() ?? new CorsSettings()).NormalisedOrigins().Length > 0)
        {
            app.UseCors(CorsSettings.PolicyName);
        }

        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseMiddleware<IdempotencyBufferingMiddleware>();

        if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Enabled"))
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();

        var dashboard = app.Configuration.GetSection(HangfireDashboardOptions.SectionName).Get<HangfireDashboardOptions>() ?? new HangfireDashboardOptions();
        if (dashboard.DashboardEnabled)
        {
            if (string.IsNullOrWhiteSpace(dashboard.DashboardUsername) || string.IsNullOrWhiteSpace(dashboard.DashboardPassword))
            {
                throw new InvalidOperationException("Hangfire:DashboardUsername and Hangfire:DashboardPassword are required when the dashboard is enabled.");
            }

            app.MapHangfireDashboard("/hangfire", new DashboardOptions
            {
                Authorization = [new BasicAuthDashboardFilter(dashboard.DashboardUsername, dashboard.DashboardPassword)],
                DisplayStorageConnectionString = false,
            }).AllowAnonymous();
        }

        var jobs = app.Configuration.GetSection(BackgroundJobOptions.SectionName).Get<BackgroundJobOptions>() ?? new BackgroundJobOptions();
        if (jobs.ServerEnabled)
        {
            RecurringJobRegistration.Register(app.Services.GetRequiredService<IRecurringJobManager>(), jobs);
        }

        return app;
    }
}
