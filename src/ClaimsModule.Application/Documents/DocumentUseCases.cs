using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Claims;
using ClaimsModule.Application.Common;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Documents;
using FluentValidation;
using Microsoft.Extensions.Logging;

namespace ClaimsModule.Application.Documents;

public static class DocumentAccess
{
    public static readonly TimeSpan ReadUrlLifetime = TimeSpan.FromHours(1);
}

public sealed record UploadClaimDocumentCommand(
    Guid ClaimId,
    DocumentType DocumentType,
    string FileName,
    string ContentType,
    long FileSizeBytes,
    Stream Content,
    string? Notes) : ICommand<DocumentDto>;

public sealed class UploadClaimDocumentCommandValidator : AbstractValidator<UploadClaimDocumentCommand>
{
    public UploadClaimDocumentCommandValidator()
    {
        RuleFor(c => c.DocumentType).IsInEnum();
        RuleFor(c => c.FileName).NotEmpty().OverridePropertyName("File");
        RuleFor(c => c.ContentType)
            .Must(type => DocumentRules.AllowedContentTypes.Contains(type ?? string.Empty))
            .WithMessage("File type is not allowed. Allowed types: PDF, JPEG, PNG, DOCX, XLSX, TXT, CSV.")
            .OverridePropertyName("File");
        RuleFor(c => c.FileSizeBytes)
            .InclusiveBetween(1, DocumentRules.MaxFileSizeBytes)
            .WithMessage("File must not be empty and must not exceed 50 MB.")
            .OverridePropertyName("File");
        RuleFor(c => c.Notes).MaximumLength(DocumentRules.MaxNotesLength);
    }
}

public sealed class UploadClaimDocumentCommandHandler(
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    IClaimRepository claims,
    IClaimDocumentRepository documents,
    IStorageServiceResolver storageResolver,
    IUnitOfWork unitOfWork,
    ILogger<UploadClaimDocumentCommandHandler> logger) : ICommandHandler<UploadClaimDocumentCommand, DocumentDto>
{
    public async Task<DocumentDto> Handle(UploadClaimDocumentCommand command, CancellationToken cancellationToken)
    {
        var actor = currentUser.RequireActor();
        var claim = await claims.GetByIdAsync(command.ClaimId, cancellationToken) ?? throw new NotFoundException(nameof(Claim), command.ClaimId);

        // New files go to the configured provider, which is recorded on the document for later reads.
        var storage = storageResolver.Current;
        var document = ClaimDocument.Upload(
            claim, command.DocumentType, command.FileName, command.ContentType, command.FileSizeBytes, command.Notes,
            storage.Provider, actor, timeProvider.GetUtcNow());
        documents.Add(document);

        // The blob is written before the database commit; if the commit fails the blob is removed again.
        await storage.UploadAsync(document.BlobPath, command.Content, document.ContentType, cancellationToken);
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            await TryDeleteOrphanAsync(storage, document.BlobPath);
            throw;
        }

        var url = await storage.GetReadUrlAsync(document.BlobPath, DocumentAccess.ReadUrlLifetime, cancellationToken);
        return new DocumentDto(
            document.Id, document.DocumentType, document.DocumentName, document.ContentType, document.FileSizeBytes,
            document.UploadedAt, document.UploadedByUserId, document.Notes, url);
    }

    private async Task TryDeleteOrphanAsync(IStorageService storage, string path)
    {
        try
        {
            await storage.DeleteAsync(path, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not delete orphaned blob {BlobPath} after a failed upload.", path);
        }
    }
}

public sealed record ListClaimDocumentsQuery(Guid ClaimId) : IQuery<IReadOnlyList<DocumentDto>>;

public sealed class ListClaimDocumentsQueryHandler(
    IClaimQueries queries,
    IStorageServiceResolver storageResolver,
    ILogger<ListClaimDocumentsQueryHandler> logger)
    : IQueryHandler<ListClaimDocumentsQuery, IReadOnlyList<DocumentDto>>
{
    public async Task<IReadOnlyList<DocumentDto>> Handle(ListClaimDocumentsQuery query, CancellationToken cancellationToken)
    {
        if (!await queries.ExistsAsync(query.ClaimId, cancellationToken))
        {
            throw new NotFoundException(nameof(Claim), query.ClaimId);
        }

        var documents = await queries.ListDocumentsAsync(query.ClaimId, cancellationToken);
        var result = new List<DocumentDto>(documents.Count);
        foreach (var stored in documents)
        {
            // Read from the storage the document was written to, not from the currently configured one. If that storage
            // is not configured here, the document is still listed, without a download link.
            var storage = storageResolver.For(stored.StorageProvider);
            if (storage is null)
            {
                logger.LogWarning(
                    "Document {DocumentId} is stored in {StorageProvider}, which is not available; listing it without a download URL.",
                    stored.Document.DocumentId,
                    stored.StorageProvider);
                result.Add(stored.Document);
                continue;
            }

            var url = await storage.GetReadUrlAsync(stored.BlobPath, DocumentAccess.ReadUrlLifetime, cancellationToken);
            result.Add(stored.Document with { DownloadUrl = url });
        }

        return result;
    }
}
