using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using ClaimsModule.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace ClaimsModule.Infrastructure.Storage;

public enum StorageProvider
{
    LocalFileSystem,
    AzureBlob,
}

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    public StorageProvider Provider { get; init; } = StorageProvider.LocalFileSystem;

    public AzureBlobStorageOptions AzureBlob { get; init; } = new();

    public LocalFileSystemStorageOptions LocalFileSystem { get; init; } = new();
}

public sealed class AzureBlobStorageOptions
{
    public string? ConnectionString { get; init; }

    public string ContainerName { get; init; } = "claim-documents";
}

public sealed class LocalFileSystemStorageOptions
{
    public string RootPath { get; init; } = "uploads";

    // Prefix for download links, e.g. https://api.example.com. Empty produces relative links.
    public string? PublicBaseUrl { get; init; }

    public string? SigningKey { get; init; }
}

// [S] §13 / BR-D-02: read access through a short-lived SAS URL; bytes are never proxied through the API.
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

// BR-D-03 local fallback. Download links are signed and expire like SAS URLs (decision Q-32).
public sealed class LocalFileSystemStorageService : IStorageService
{
    public const string DownloadRoute = "/api/files/local";

    private readonly string _root;
    private readonly string _publicBaseUrl;
    private readonly byte[] _signingKey;
    private readonly TimeProvider _timeProvider;

    public LocalFileSystemStorageService(IOptions<StorageOptions> options, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(options);
        var settings = options.Value.LocalFileSystem;
        if (string.IsNullOrWhiteSpace(settings.SigningKey) || settings.SigningKey.Length < 32)
        {
            throw new InvalidOperationException("Storage:LocalFileSystem:SigningKey (at least 32 characters) is required for the local storage provider.");
        }

        _root = Path.GetFullPath(settings.RootPath);
        _publicBaseUrl = (settings.PublicBaseUrl ?? string.Empty).TrimEnd('/');
        _signingKey = Encoding.UTF8.GetBytes(settings.SigningKey);
        _timeProvider = timeProvider;
    }

    public async Task<StoredFile> UploadAsync(string path, Stream content, string contentType, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        var fullPath = Resolve(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        await using var file = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        await content.CopyToAsync(file, cancellationToken);
        return new StoredFile(path, file.Length);
    }

    public Task<Uri> GetReadUrlAsync(string path, TimeSpan timeToLive, CancellationToken cancellationToken = default)
    {
        var expires = _timeProvider.GetUtcNow().Add(timeToLive).ToUnixTimeSeconds();
        var url = string.Create(
            CultureInfo.InvariantCulture,
            $"{_publicBaseUrl}{DownloadRoute}?path={Uri.EscapeDataString(path)}&expires={expires}&signature={Sign(path, expires)}");
        return Task.FromResult(new Uri(url, UriKind.RelativeOrAbsolute));
    }

    public Task DeleteAsync(string path, CancellationToken cancellationToken = default)
    {
        var fullPath = Resolve(path);
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        return Task.CompletedTask;
    }

    public Stream? OpenRead(string path, long expires, string signature)
    {
        if (expires < _timeProvider.GetUtcNow().ToUnixTimeSeconds()
            || !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Sign(path, expires)), Encoding.ASCII.GetBytes(signature ?? string.Empty)))
        {
            return null;
        }

        var fullPath = Resolve(path);
        return File.Exists(fullPath) ? File.OpenRead(fullPath) : null;
    }

    private string Sign(string path, long expires)
    {
        var payload = Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"{path}|{expires}"));
        return Convert.ToHexString(HMACSHA256.HashData(_signingKey, payload));
    }

    private string Resolve(string path)
    {
        var fullPath = Path.GetFullPath(Path.Combine(_root, path));
        if (!fullPath.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The storage path escapes the storage root.");
        }

        return fullPath;
    }
}
