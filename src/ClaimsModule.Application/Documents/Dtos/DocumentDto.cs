using ClaimsModule.Domain.Documents;

namespace ClaimsModule.Application.Documents.Dtos;

public sealed record DocumentDto(
    Guid DocumentId,
    DocumentType DocumentType,
    string DocumentName,
    string ContentType,
    long FileSizeBytes,
    DateTimeOffset UploadedAt,
    Guid UploadedByUserId,
    string? Notes,
    Uri? DownloadUrl);
