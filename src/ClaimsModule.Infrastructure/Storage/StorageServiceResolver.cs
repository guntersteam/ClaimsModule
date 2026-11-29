using System.Collections.Concurrent;
using ClaimsModule.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ClaimsModule.Infrastructure.Storage;

// Storage services are registered as keyed IStorageService, keyed by provider name. They are created on first use, so a
// provider that is not configured (no connection string / signing key) only fails when it is actually needed.
public sealed class StorageServiceResolver(
    IServiceProvider services,
    IOptions<StorageOptions> options,
    ILogger<StorageServiceResolver> logger) : IStorageServiceResolver
{
    private readonly ConcurrentDictionary<string, IStorageService?> _resolved = new(StringComparer.Ordinal);

    // Resolved directly so a misconfigured write provider surfaces its own error message.
    public IStorageService Current => services.GetRequiredKeyedService<IStorageService>(options.Value.Provider.ToString());

    public IStorageService? For(string provider)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        return _resolved.GetOrAdd(provider, Resolve);
    }

    private IStorageService? Resolve(string provider)
    {
        try
        {
            var storage = services.GetKeyedService<IStorageService>(provider);
            if (storage is null)
            {
                logger.LogWarning("Unknown storage provider {StorageProvider}; documents stored there cannot be read.", provider);
            }

            return storage;
        }
        catch (InvalidOperationException ex)
        {
            logger.LogWarning(ex, "Storage provider {StorageProvider} is not configured; documents stored there cannot be read.", provider);
            return null;
        }
    }
}
