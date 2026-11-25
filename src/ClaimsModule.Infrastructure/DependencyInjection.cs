using ClaimsModule.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimsModule.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddScoped<JobExecutionContext>();
        services.AddScoped<JobCurrentUser>();
        services.AddScoped<JobCorrelationContext>();

        return services;
    }
}
