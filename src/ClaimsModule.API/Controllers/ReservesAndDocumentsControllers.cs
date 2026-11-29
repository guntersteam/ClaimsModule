using ClaimsModule.API.Auth;
using ClaimsModule.API.Hosting;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Claims;
using ClaimsModule.Application.Documents;
using ClaimsModule.Application.Reserves;
using ClaimsModule.Domain.Documents;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Infrastructure.Storage;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimsModule.API.Controllers;

public sealed record SubmitReserveRequest(ReserveComponentType Component, ReserveTransactionType TransactionType, decimal? Amount, string? ChangeReason);

public sealed record RejectReserveRequest(string? RejectionReason);

[ApiController]
[Route("api/claims/{claimId:guid}/reserves")]
public sealed class ReservesController(ISender sender) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<ReserveTransactionResult>> Submit(Guid claimId, SubmitReserveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new SubmitReserveTransactionCommand(claimId, request.Component, request.TransactionType, request.Amount, request.ChangeReason),
            cancellationToken);
        return CreatedAtAction(nameof(Get), new { claimId }, result);
    }

    [HttpGet]
    public Task<ClaimReservesDto> Get(Guid claimId, CancellationToken cancellationToken) =>
        sender.Send(new GetClaimReservesQuery(claimId), cancellationToken);

    [HttpPost("{transactionId:guid}/approve")]
    [Authorize(Policy = Policies.SupervisorOrManager)]
    public Task<ReserveTransactionDto> Approve(Guid claimId, Guid transactionId, CancellationToken cancellationToken) =>
        sender.Send(new DecideReserveTransactionCommand(claimId, transactionId, ReserveDecision.Approve, null), cancellationToken);

    [HttpPost("{transactionId:guid}/reject")]
    [Authorize(Policy = Policies.SupervisorOrManager)]
    public Task<ReserveTransactionDto> Reject(Guid claimId, Guid transactionId, RejectReserveRequest request, CancellationToken cancellationToken) =>
        sender.Send(new DecideReserveTransactionCommand(claimId, transactionId, ReserveDecision.Reject, request.RejectionReason), cancellationToken);

    [HttpPost("{transactionId:guid}/retract")]
    public Task<ReserveTransactionDto> Retract(Guid claimId, Guid transactionId, CancellationToken cancellationToken) =>
        sender.Send(new DecideReserveTransactionCommand(claimId, transactionId, ReserveDecision.Retract, null), cancellationToken);

    [HttpPost("{transactionId:guid}/retry-posting")]
    public async Task<ActionResult<ReserveTransactionDto>> RetryPosting(Guid claimId, Guid transactionId, CancellationToken cancellationToken) =>
        Accepted(await sender.Send(new RetryReservePostingCommand(claimId, transactionId), cancellationToken));
}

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

// Signed, expiring download links for the local storage fallback (BR-D-03, decision Q-32). Anonymous on purpose:
// the browser opens the link in a new tab without the API token; the signature is the authorisation.
[ApiController]
[Route(LocalFileSystemStorageService.DownloadRoute)]
[AllowAnonymous]
// Served whatever Storage:Provider is, so documents written locally stay downloadable after a switch to Azure Blob.
public sealed class LocalFilesController(IStorageServiceResolver storageResolver) : ControllerBase
{
    private static readonly FileExtensionContentTypeProvider ContentTypes = new();

    [HttpGet]
    public IActionResult Download([FromQuery] string path, [FromQuery] long expires, [FromQuery] string signature)
    {
        // Without a configured local provider (no signing key) the signature cannot be checked.
        if (storageResolver.For(nameof(StorageProvider.LocalFileSystem)) is null)
        {
            return NotFound();
        }

        var stream = HttpContext.RequestServices.GetRequiredService<LocalFileSystemStorageService>().OpenRead(path, expires, signature);
        if (stream is null)
        {
            return NotFound();
        }

        var fileName = Path.GetFileName(path);
        return File(stream, ContentTypes.TryGetContentType(fileName, out var type) ? type : "application/octet-stream", fileName);
    }
}
