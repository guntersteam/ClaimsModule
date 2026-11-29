using ClaimsModule.API.Hosting;
using ClaimsModule.Application.Documents.Commands.UploadClaimDocument;
using ClaimsModule.Application.Documents.Dtos;
using ClaimsModule.Application.Documents.Queries.ListClaimDocuments;
using ClaimsModule.Domain.Documents;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ClaimsModule.API.Controllers;

[ApiController]
[Route("api/claims/{claimId:guid}/documents")]
public sealed class DocumentsController(ISender sender) : ControllerBase
{
    [HttpPost]
    [RequestSizeLimit(ApiHosting.MaxUploadRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = ApiHosting.MaxUploadRequestBytes)]
    public async Task<ActionResult<DocumentDto>> Upload(
        Guid claimId,
        IFormFile? file,
        [FromForm] DocumentType documentType,
        [FromForm] string? notes,
        CancellationToken cancellationToken)
    {
        if (file is null)
        {
            throw new Application.Common.RequestValidationException(new Dictionary<string, string[]> { ["File"] = ["A file is required."] });
        }

        await using var content = file.OpenReadStream();
        var document = await sender.Send(
            new UploadClaimDocumentCommand(claimId, documentType, file.FileName, file.ContentType, file.Length, content, notes),
            cancellationToken);
        return CreatedAtAction(nameof(List), new { claimId }, document);
    }

    [HttpGet]
    public Task<IReadOnlyList<DocumentDto>> List(Guid claimId, CancellationToken cancellationToken) =>
        sender.Send(new ListClaimDocumentsQuery(claimId), cancellationToken);
}
