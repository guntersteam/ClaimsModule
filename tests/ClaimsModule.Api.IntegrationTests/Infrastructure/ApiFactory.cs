using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClaimsModule.API.Controllers;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Infrastructure.Storage;
using ClaimsModule.Persistence;
using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ClaimsModule.Api.IntegrationTests.Infrastructure;

// Real host, real SQL Server (throwaway database per run), deterministic test doubles for the Hangfire client,
// the clock, the external General Ledger and blob storage.
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string OtherOrganisationUser = "otto.other";
    public static readonly Guid DefaultOrganisationId = Guid.Parse("5f0c8a3e-0d7b-4a43-9a52-1c3f7e2b9d10");
    public static readonly Guid OtherOrganisationId = Guid.Parse("0e7d3c2b-1111-4222-8333-444455556666");

    private const string LocalDb = "Server=(localdb)\\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True";
    private readonly ConcurrentDictionary<string, string> _tokens = new();
    private readonly string _uploadRoot = Path.Combine(Path.GetTempPath(), $"claims-uploads-{Guid.NewGuid():N}");

    public ApiFactory()
    {
        var server = Environment.GetEnvironmentVariable("ConnectionStrings__ClaimsDb");
        ConnectionString = new SqlConnectionStringBuilder(string.IsNullOrWhiteSpace(server) ? LocalDb : server)
        {
            InitialCatalog = $"ClaimsModuleApiTests_{Guid.NewGuid():N}",
        }.ConnectionString;
    }

    public static JsonSerializerOptions Json { get; } = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public string ConnectionString { get; }

    public RecordingJobClient Jobs { get; } = new();

    public TestClock Clock { get; } = new();

    public TestGeneralLedger GeneralLedger { get; } = new();

    public async Task<HttpClient> ClientForAsync(string username)
    {
        var token = _tokens.GetOrAdd(username, _ => string.Empty);
        if (token.Length == 0)
        {
            using var anonymous = CreateClient();
            var response = await anonymous.PostAsJsonAsync("/api/auth/mock-login", new MockLoginRequest(username));
            response.EnsureSuccessStatusCode();
            token = (await response.Content.ReadFromJsonAsync<MockLoginResponse>(Json))!.AccessToken;
            _tokens[username] = token;
        }

        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public async Task RunRecordedJobAsync(Job job)
    {
        await using var scope = Services.CreateAsyncScope();
        var instance = scope.ServiceProvider.GetRequiredService(job.Type);
        await (Task)job.Method.Invoke(instance, job.Args.ToArray())!;
    }

    public async Task RunJobAsync<TJob>(Func<TJob, Task> run)
        where TJob : notnull
    {
        await using var scope = Services.CreateAsyncScope();
        await run(scope.ServiceProvider.GetRequiredService<TJob>());
    }

    public async Task<T> ScalarAsync<T>(string sql)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        return (T)(await command.ExecuteScalarAsync())!;
    }

    public async Task ExecuteSqlAsync(string sql)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    public async Task InitializeAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ClaimsDbContext>().Database.MigrateAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await using (var scope = Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ClaimsDbContext>().Database.EnsureDeletedAsync();
        }

        if (Directory.Exists(_uploadRoot))
        {
            Directory.Delete(_uploadRoot, recursive: true);
        }

        await base.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        var settings = new Dictionary<string, string>
        {
            ["ConnectionStrings:ClaimsDb"] = ConnectionString,
            ["Auth:MockLoginEnabled"] = "true",
            ["Auth:Jwt:SigningKey"] = "integration-tests-signing-key-0123456789abcdef",
            ["Auth:MockUsers:4:Username"] = OtherOrganisationUser,
            ["Auth:MockUsers:4:UserId"] = "0e7d3c2b-0000-4000-8000-000000000099",
            ["Auth:MockUsers:4:DisplayName"] = "Otto Other",
            ["Auth:MockUsers:4:Role"] = "Manager",
            ["Auth:MockUsers:4:OrganisationId"] = OtherOrganisationId.ToString(),
            ["Storage:Provider"] = "LocalFileSystem",
            ["Storage:LocalFileSystem:RootPath"] = _uploadRoot,
            ["Storage:LocalFileSystem:SigningKey"] = "integration-tests-file-signing-key-0123456789",
            ["BackgroundJobs:ServerEnabled"] = "false",
            ["Hangfire:DashboardEnabled"] = "false",
        };
        foreach (var (key, value) in settings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IBackgroundJobClient>();
            services.AddSingleton<IBackgroundJobClient>(Jobs);
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            services.RemoveAll<IGeneralLedger>();
            services.AddSingleton<IGeneralLedger>(GeneralLedger);
            // Later keyed registrations win: local storage is wrapped to inject failures, Azure Blob is in memory.
            services.AddSingleton<FlakyStorage>();
            services.AddSingleton<FakeBlobStorage>();
            services.AddKeyedSingleton<IStorageService>(nameof(StorageProvider.LocalFileSystem), (sp, _) => sp.GetRequiredService<FlakyStorage>());
            services.AddKeyedSingleton<IStorageService>(nameof(StorageProvider.AzureBlob), (sp, _) => sp.GetRequiredService<FakeBlobStorage>());
        });
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "Api";
}

public sealed class TestClock : TimeProvider
{
    public TimeSpan Offset { get; set; }

    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Offset;
}

public sealed class RecordingJobClient : IBackgroundJobClient
{
    private readonly ConcurrentQueue<Job> _jobs = new();

    public IReadOnlyList<Job> All => [.. _jobs];

    public IReadOnlyList<Job> Of<T>() => _jobs.Where(j => j.Type == typeof(T)).ToList();

    public string Create(Job job, IState state)
    {
        _jobs.Enqueue(job);
        return Guid.NewGuid().ToString("N");
    }

    public bool ChangeState(string jobId, IState state, string expectedState) => true;
}

public sealed class TestGeneralLedger : IGeneralLedger
{
    private readonly ConcurrentQueue<string> _received = new();
    private int _failuresBeforeAccept;
    private int _failuresAfterAccept;

    public IReadOnlyList<string> Received => [.. _received];

    public void FailNext(int times) => Interlocked.Exchange(ref _failuresBeforeAccept, times);

    public void FailAfterAcceptingNext(int times) => Interlocked.Exchange(ref _failuresAfterAccept, times);

    public Task PostAsync(GlJournalEntry entry, CancellationToken cancellationToken = default)
    {
        if (Interlocked.Decrement(ref _failuresBeforeAccept) >= 0)
        {
            throw new InvalidOperationException("Simulated GL outage.");
        }

        _received.Enqueue(entry.IdempotencyKey);
        return Interlocked.Decrement(ref _failuresAfterAccept) >= 0
            ? throw new InvalidOperationException("Simulated crash after the GL accepted the entry.")
            : Task.CompletedTask;
    }
}

public sealed class FlakyStorage(LocalFileSystemStorageService inner) : IStorageService
{
    private int _failures;

    public string Provider => inner.Provider;

    public void FailNextUpload() => Interlocked.Exchange(ref _failures, 1);

    public Task<StoredFile> UploadAsync(string path, Stream content, string contentType, CancellationToken cancellationToken = default) =>
        Interlocked.Exchange(ref _failures, 0) == 1
            ? throw new IOException("Simulated storage outage.")
            : inner.UploadAsync(path, content, contentType, cancellationToken);

    public Task<Uri> GetReadUrlAsync(string path, TimeSpan timeToLive, CancellationToken cancellationToken = default) =>
        inner.GetReadUrlAsync(path, timeToLive, cancellationToken);

    public Task DeleteAsync(string path, CancellationToken cancellationToken = default) => inner.DeleteAsync(path, cancellationToken);
}

// In-memory stand-in for Azure Blob storage; read URLs point at a fake host, as SAS URLs would.
public sealed class FakeBlobStorage : IStorageService
{
    public const string Host = "fakeblob.test";

    private readonly ConcurrentDictionary<string, byte[]> _blobs = new(StringComparer.Ordinal);

    public string Provider => nameof(StorageProvider.AzureBlob);

    public IReadOnlyCollection<string> Paths => [.. _blobs.Keys];

    public async Task<StoredFile> UploadAsync(string path, Stream content, string contentType, CancellationToken cancellationToken = default)
    {
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        _blobs[path] = buffer.ToArray();
        return new StoredFile(path, buffer.Length);
    }

    public Task<Uri> GetReadUrlAsync(string path, TimeSpan timeToLive, CancellationToken cancellationToken = default) =>
        Task.FromResult(new Uri($"https://{Host}/claim-documents/{path}?sig=test"));

    public Task DeleteAsync(string path, CancellationToken cancellationToken = default)
    {
        _blobs.TryRemove(path, out _);
        return Task.CompletedTask;
    }
}

internal static class ReflectionExtensions
{
    public static T? Attribute<T>(this MethodInfo method)
        where T : System.Attribute => method.GetCustomAttribute<T>();
}
