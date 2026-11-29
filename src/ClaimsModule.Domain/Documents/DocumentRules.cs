using System.Collections.Frozen;

namespace ClaimsModule.Domain.Documents;

public static class DocumentRules
{
    public const long MaxFileSizeBytes = 50L * 1024 * 1024;
    public const int MaxFileNameLength = 255;
    public const int MaxNotesLength = 500;
    public const int MaxStorageProviderLength = 50;

    public static FrozenSet<string> AllowedContentTypes { get; } = new[]
    {
        "application/pdf",
        "image/jpeg",
        "image/png",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        "text/plain",
        "text/csv",
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);
}
