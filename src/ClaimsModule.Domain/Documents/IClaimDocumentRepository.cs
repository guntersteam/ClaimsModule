namespace ClaimsModule.Domain.Documents;

public interface IClaimDocumentRepository
{
    Task<ClaimDocument?> GetByIdAsync(Guid documentId, CancellationToken cancellationToken = default);

    void Add(ClaimDocument document);
}
