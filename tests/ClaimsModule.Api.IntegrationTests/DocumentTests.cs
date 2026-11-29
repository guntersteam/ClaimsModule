using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClaimsModule.Api.IntegrationTests.Infrastructure;
using ClaimsModule.Application.Claims;
using ClaimsModule.Domain.Auditing;
using ClaimsModule.Domain.Documents;
using ClaimsModule.Infrastructure.Storage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimsModule.Api.IntegrationTests;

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
    public async Task Documents_are_read_from_the_storage_they_were_written_to_after_the_provider_changes()
    {
        var claim = await CreateClaimAsync();
        var client = await Factory.ClientForAsync(Users.Handler);
        var local = await UploadAsync(client, claim.ClaimId, Pdf);

        // Same database, but the host now writes new files to Azure Blob.
        var azureMode = Factory.WithWebHostBuilder(builder => builder.UseSetting("Storage:Provider", nameof(StorageProvider.AzureBlob)));
        using var azureClient = azureMode.CreateClient();
        azureClient.DefaultRequestHeaders.Authorization = client.DefaultRequestHeaders.Authorization;
        byte[] blobBytes = [.. "%PDF-1.4 blob document"u8];
        var blob = await UploadAsync(azureClient, claim.ClaimId, blobBytes);

        Assert.Single(azureMode.Services.GetRequiredService<FakeBlobStorage>().Paths);
        Assert.Equal(nameof(StorageProvider.LocalFileSystem), await StorageProviderOfAsync(local.DocumentId));
        Assert.Equal(nameof(StorageProvider.AzureBlob), await StorageProviderOfAsync(blob.DocumentId));

        var listed = (await azureClient.GetFromJsonAsync<List<DocumentDto>>($"/api/claims/{claim.ClaimId}/documents", ApiFactory.Json))!;
        Assert.Equal(FakeBlobStorage.Host, listed.Single(d => d.DocumentId == blob.DocumentId).DownloadUrl!.Host);

        // The locally stored document keeps its signed local link and still downloads while Azure Blob is the write target.
        var localUrl = listed.Single(d => d.DocumentId == local.DocumentId).DownloadUrl!;
        Assert.StartsWith(LocalFileSystemStorageService.DownloadRoute, localUrl.ToString(), StringComparison.Ordinal);
        using var anonymous = azureMode.CreateClient();
        var download = await anonymous.GetAsync(localUrl);
        await EnsureStatusAsync(download, HttpStatusCode.OK);
        Assert.Equal(Pdf, await download.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task A_document_in_a_storage_that_is_not_available_is_listed_without_a_download_link()
    {
        var claim = await CreateClaimAsync();
        var client = await Factory.ClientForAsync(Users.Handler);
        var uploaded = await UploadAsync(client, claim.ClaimId, Pdf);
        await Factory.ExecuteSqlAsync($"UPDATE ClaimDocuments SET StorageProvider = 'RetiredStorage' WHERE ClaimDocumentId = '{uploaded.DocumentId}'");

        var listed = Assert.Single(await GetAsync<List<DocumentDto>>($"/api/claims/{claim.ClaimId}/documents"));

        Assert.Equal(uploaded.DocumentId, listed.DocumentId);
        Assert.Null(listed.DownloadUrl);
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

    private static async Task<DocumentDto> UploadAsync(HttpClient client, Guid claimId, byte[] bytes)
    {
        var response = await client.PostAsync($"/api/claims/{claimId}/documents", Upload(bytes));
        await EnsureStatusAsync(response, HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<DocumentDto>(ApiFactory.Json))!;
    }

    private Task<string> StorageProviderOfAsync(Guid documentId) =>
        Factory.ScalarAsync<string>($"SELECT StorageProvider FROM ClaimDocuments WHERE ClaimDocumentId = '{documentId}'");
}
