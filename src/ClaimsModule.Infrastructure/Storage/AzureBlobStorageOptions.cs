namespace ClaimsModule.Infrastructure.Storage;

public sealed class AzureBlobStorageOptions
{
    public string? ConnectionString { get; init; }

    public string ContainerName { get; init; } = "claim-documents";
}
