namespace ClaimsModule.Infrastructure.Storage;

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    public StorageProvider Provider { get; init; } = StorageProvider.LocalFileSystem;

    public AzureBlobStorageOptions AzureBlob { get; init; } = new();

    public LocalFileSystemStorageOptions LocalFileSystem { get; init; } = new();
}
