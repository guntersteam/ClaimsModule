using ClaimsModule.Application.Abstractions;

namespace ClaimsModule.API.ExecutionContext;

internal static class ExecutionContextRegistration
{
    public static IServiceCollection AddExecutionContext(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.Configure<TenancyOptions>(configuration.GetSection(TenancyOptions.SectionName));

        services.AddScoped<HttpCurrentUser>();
        services.AddScoped<HttpCorrelationContext>();
        services.AddScoped<ICurrentUser, ExecutionCurrentUser>();
        services.AddScoped<ICorrelationContext, ExecutionCorrelationContext>();

        return services;
    }
}
