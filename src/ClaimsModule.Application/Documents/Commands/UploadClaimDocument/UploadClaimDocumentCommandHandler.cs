using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Common;
using ClaimsModule.Application.Documents.Dtos;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Documents;
using Microsoft.Extensions.Logging;

namespace ClaimsModule.Application.Documents.Commands.UploadClaimDocument;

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
