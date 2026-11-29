using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Documents.Dtos;
using ClaimsModule.Domain.Documents;

namespace ClaimsModule.Application.Documents.Commands.UploadClaimDocument;

public sealed record UploadClaimDocumentCommand(
    Guid ClaimId,
    DocumentType DocumentType,
    string FileName,
    string ContentType,
    long FileSizeBytes,
    Stream Content,
    string? Notes) : ICommand<DocumentDto>;
