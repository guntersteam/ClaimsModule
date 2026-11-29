using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Documents.Dtos;

namespace ClaimsModule.Application.Documents.Queries.ListClaimDocuments;

public sealed record ListClaimDocumentsQuery(Guid ClaimId) : IQuery<IReadOnlyList<DocumentDto>>;
