using ClaimsModule.Domain.Documents;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence.Repositories;

internal sealed class ClaimDocumentRepository(ClaimsDbContext context) : IClaimDocumentRepository
{
    public Task<ClaimDocument?> GetByIdAsync(Guid documentId, CancellationToken cancellationToken = default) =>
        context.ClaimDocuments.FirstOrDefaultAsync(d => d.Id == documentId, cancellationToken);

    public void Add(ClaimDocument document) => context.ClaimDocuments.Add(document);
}
