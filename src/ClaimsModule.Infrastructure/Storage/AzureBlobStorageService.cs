using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using ClaimsModule.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace ClaimsModule.Infrastructure.Storage;

public sealed class AzureBlobStorageService : IStorageService
{
    private readonly BlobContainerClient _container;
    private readonly TimeProvider _timeProvider;
    private int _containerEnsured;

    public AzureBlobStorageService(IOptions<StorageOptions> options, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(options);
        var settings = options.Value.AzureBlob;
        if (string.IsNullOrWhiteSpace(settings.ConnectionString))
        {
            throw new InvalidOperationException("Storage:AzureBlob:ConnectionString is required when Storage:Provider is AzureBlob.");
        }

        _container = new BlobContainerClient(settings.ConnectionString, settings.ContainerName);
        _timeProvider = timeProvider;
    }

    public string Provider => nameof(StorageProvider.AzureBlob);

    public async Task<StoredFile> UploadAsync(string path, Stream content, string contentType, CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref _containerEnsured, 1) == 0)
        {
            await _container.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: cancellationToken);
        }

        var blob = _container.GetBlobClient(path);
        await blob.UploadAsync(content, new BlobUploadOptions { HttpHeaders = new BlobHttpHeaders { ContentType = contentType } }, cancellationToken);
        var properties = await blob.GetPropertiesAsync(cancellationToken: cancellationToken);
        return new StoredFile(path, properties.Value.ContentLength);
    }

    public Task<Uri> GetReadUrlAsync(string path, TimeSpan timeToLive, CancellationToken cancellationToken = default)
    {
        var blob = _container.GetBlobClient(path);
        if (!blob.CanGenerateSasUri)
        {
            throw new InvalidOperationException("The Azure Blob connection string must contain an account key to issue SAS URLs.");
        }

        return Task.FromResult(blob.GenerateSasUri(BlobSasPermissions.Read, _timeProvider.GetUtcNow().Add(timeToLive)));
    }

    public Task DeleteAsync(string path, CancellationToken cancellationToken = default) =>
        _container.GetBlobClient(path).DeleteIfExistsAsync(cancellationToken: cancellationToken);
}
