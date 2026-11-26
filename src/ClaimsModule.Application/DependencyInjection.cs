using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Behaviors;
using ClaimsModule.Application.Claims;
using ClaimsModule.Application.DomainEvents;
using ClaimsModule.Domain.Claims.Services;
using ClaimsModule.Domain.Reserves.Services;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimsModule.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuration)
    {
        var assembly = typeof(DependencyInjection).Assembly;

        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(assembly);

            // Order = outermost first.
            cfg.AddOpenBehavior(typeof(LoggingBehavior<,>));
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
            cfg.AddOpenBehavior(typeof(UnitOfWorkBehavior<,>));
        });

        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);

        // AutoMapper 15 is commercially licensed (free Community tier); without a key it only logs a warning.
        services.AddAutoMapper(cfg => cfg.LicenseKey = configuration["AutoMapper:LicenseKey"], assembly);

        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
        services.AddScoped<ClaimWorkspace>();
        services.AddSingleton<ClaimValidator>();
        services.AddSingleton<ReservingService>();
        services.AddSingleton(TimeProvider.System);

        return services;
    }
}
