using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Claims.Abstractions;
using ClaimsModule.Application.Common;
using ClaimsModule.Application.Documents.Dtos;
using ClaimsModule.Domain.Claims;
using Microsoft.Extensions.Logging;

namespace ClaimsModule.Application.Documents.Queries.ListClaimDocuments;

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
