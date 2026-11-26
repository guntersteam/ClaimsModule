using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClaimsModule.Api.IntegrationTests.Infrastructure;
using ClaimsModule.Application.Claims;
using ClaimsModule.Domain.Auditing;
using ClaimsModule.Domain.Documents;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimsModule.Api.IntegrationTests;

// [S] §7 documents, BR-D-01..03, decision Q-32 (local storage fallback with signed URLs).
public sealed class DocumentTests(ApiFactory factory) : ApiTestBase(factory)
{
    private static readonly byte[] Pdf = "%PDF-1.4 test document"u8.ToArray();

    internal static MultipartFormDataContent Upload(byte[] bytes, string contentType = "application/pdf", string fileName = "police report.pdf", string? boundary = null)
    {
        var form = boundary is null ? new MultipartFormDataContent() : new MultipartFormDataContent(boundary);
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(file, "file", fileName);
        form.Add(new StringContent(nameof(DocumentType.PoliceReport)), "documentType");
        form.Add(new StringContent("Scanned copy"), "notes");
        return form;
    }

    [Fact]
    public async Task Upload_stores_the_file_audits_it_and_lists_it_with_a_signed_download_link()
    {
        var claim = await CreateClaimAsync();
        var client = await Factory.ClientForAsync(Users.Handler);

        var response = await client.PostAsync($"/api/claims/{claim.ClaimId}/documents", Upload(Pdf));
        await EnsureStatusAsync(response, HttpStatusCode.Created);
        var uploaded = (await response.Content.ReadFromJsonAsync<DocumentDto>(ApiFactory.Json))!;

        var listed = Assert.Single(await GetAsync<List<DocumentDto>>($"/api/claims/{claim.ClaimId}/documents"));
        Assert.Equal((uploaded.DocumentId, "police report.pdf", Pdf.LongLength), (listed.DocumentId, listed.DocumentName, listed.FileSizeBytes));
        Assert.NotNull(listed.DownloadUrl);
        Assert.Equal(1, await AuditCountAsync(claim.ClaimId, AuditEventType.DocumentUploaded));

        using var anonymous = Factory.CreateClient();
        var download = await anonymous.GetAsync(listed.DownloadUrl);
        await EnsureStatusAsync(download, HttpStatusCode.OK);
        Assert.Equal(Pdf, await download.Content.ReadAsByteArrayAsync());

        var url = listed.DownloadUrl!.ToString();
        var at = url.IndexOf("signature=", StringComparison.Ordinal) + "signature=".Length;
        var tampered = string.Concat(url.AsSpan(0, at), url[at] == '0' ? "1" : "0", url.AsSpan(at + 1));
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync(tampered)).StatusCode);
    }

    [Fact]
    public async Task Disallowed_file_types_are_rejected()
    {
        var claim = await CreateClaimAsync();
        var client = await Factory.ClientForAsync(Users.Handler);

        var response = await client.PostAsync($"/api/claims/{claim.ClaimId}/documents", Upload([1, 2, 3], "application/x-msdownload", "setup.exe"));

        Assert.Contains("File", ErrorKeys(await ProblemAsync(response, HttpStatusCode.UnprocessableEntity)));
    }

    [Fact]
    public async Task Storage_failure_returns_500_and_leaves_no_document_or_audit_entry()
    {
        var claim = await CreateClaimAsync();
        var client = await Factory.ClientForAsync(Users.Handler);
        Factory.Services.GetRequiredService<FlakyStorage>().FailNextUpload();

        var response = await client.PostAsync($"/api/claims/{claim.ClaimId}/documents", Upload(Pdf));

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Empty(await GetAsync<List<DocumentDto>>($"/api/claims/{claim.ClaimId}/documents"));
        Assert.Equal(0, await AuditCountAsync(claim.ClaimId, AuditEventType.DocumentUploaded));
    }
}
