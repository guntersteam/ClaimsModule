namespace ClaimsModule.Application.Documents.Dtos;

public sealed record StoredDocument(DocumentDto Document, string BlobPath, string StorageProvider);
