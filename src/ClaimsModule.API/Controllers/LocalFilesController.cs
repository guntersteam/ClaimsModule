using ClaimsModule.Application.Abstractions;
using ClaimsModule.Infrastructure.Storage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;

namespace ClaimsModule.API.Controllers;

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
