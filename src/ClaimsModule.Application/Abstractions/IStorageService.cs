namespace ClaimsModule.Application.Abstractions;

public interface IStorageService
{
    // Name stored with each document (ClaimDocuments.StorageProvider) so later reads go to the same storage.
    string Provider { get; }

    Task<StoredFile> UploadAsync(string path, Stream content, string contentType, CancellationToken cancellationToken = default);

    Task<Uri> GetReadUrlAsync(string path, TimeSpan timeToLive, CancellationToken cancellationToken = default);

    Task DeleteAsync(string path, CancellationToken cancellationToken = default);
}
