namespace ClaimsModule.Infrastructure.Storage;

public sealed class LocalFileSystemStorageOptions
{
    public string RootPath { get; init; } = "uploads";

    public string? PublicBaseUrl { get; init; }

    public string? SigningKey { get; init; }
}
