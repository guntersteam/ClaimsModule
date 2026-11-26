using ClaimsModule.Application.Abstractions;
using ClaimsModule.Infrastructure.BackgroundJobs;
using ClaimsModule.Infrastructure.Storage;
using Hangfire;
using Hangfire.SqlServer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ClaimsModule.Infrastructure;

public static class DependencyInjection
{
    public const string HangfireSchema = "HangFire";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddScoped<JobExecutionContext>();
        services.AddScoped<JobCurrentUser>();
        services.AddScoped<JobCorrelationContext>();

        services.Configure<StorageOptions>(configuration.GetSection(StorageOptions.SectionName));
        services.AddSingleton<LocalFileSystemStorageService>();
        services.AddSingleton<AzureBlobStorageService>();
        services.AddSingleton<IStorageService>(sp =>
            sp.GetRequiredService<IOptions<StorageOptions>>().Value.Provider == StorageProvider.AzureBlob
                ? sp.GetRequiredService<AzureBlobStorageService>()
                : sp.GetRequiredService<LocalFileSystemStorageService>());

        services.AddSingleton<IGeneralLedger, SimulatedGeneralLedger>();
        services.AddScoped<IGlPostingScheduler, HangfireGlPostingScheduler>();

        services.AddTransient<PostGlReserveChangeJob>();
        services.AddTransient<SlaMonitoringJob>();
        services.AddTransient<GlPostingRecoveryJob>();
        services.AddTransient<IdempotencyPurgeJob>();
        services.AddTransient<TenantFanOutJob>();

        var jobOptions = configuration.GetSection(BackgroundJobOptions.SectionName).Get<BackgroundJobOptions>() ?? new BackgroundJobOptions();
        services.Configure<BackgroundJobOptions>(configuration.GetSection(BackgroundJobOptions.SectionName));

        var connectionString = configuration.GetConnectionString("ClaimsDb")
            ?? throw new InvalidOperationException("Connection string 'ClaimsDb' is not configured.");

        services.AddHangfire(cfg => cfg
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UseSqlServerStorage(connectionString, new SqlServerStorageOptions
            {
                SchemaName = HangfireSchema,
                PrepareSchemaIfNecessary = true,
                QueuePollInterval = TimeSpan.FromSeconds(5),
            }));

        if (jobOptions.ServerEnabled)
        {
            services.AddHangfireServer(o =>
            {
                if (jobOptions.WorkerCount is { } workers)
                {
                    o.WorkerCount = workers;
                }
            });
        }

        return services;
    }
}
