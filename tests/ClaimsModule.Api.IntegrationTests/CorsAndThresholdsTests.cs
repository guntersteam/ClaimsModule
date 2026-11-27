using System.Net;
using ClaimsModule.Api.IntegrationTests.Infrastructure;
using ClaimsModule.Application.ReferenceData;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ClaimsModule.Api.IntegrationTests;

// Phase 4 backend changes: decision F-4 (thresholds endpoint) and F-1 (configuration-driven CORS).
public sealed class CorsAndThresholdsTests(ApiFactory factory) : ApiTestBase(factory)
{
    private const string SpaOrigin = "https://claims-spa.example.test";

    [Fact]
    public async Task Reserve_authority_thresholds_are_the_domain_values()
    {
        var thresholds = await GetAsync<ReserveAuthorityThresholdsDto>("/api/reference/reserve-authority-thresholds");

        Assert.Equal(new ReserveAuthorityThresholdsDto(10_000m, 100_000m, 10_000_000m, 10_000_000m), thresholds);
    }

    [Fact]
    public async Task Without_configured_origins_no_cors_headers_are_sent()
    {
        using var client = Factory.CreateClient();

        var response = await client.SendAsync(Preflight(SpaOrigin));

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Configured_origin_gets_preflight_and_exposed_correlation_header()
    {
        using var withCors = Factory.WithWebHostBuilder(b => b.UseSetting("Cors:AllowedOrigins:0", SpaOrigin + "/"));
        using var client = withCors.CreateClient();

        var preflight = await client.SendAsync(Preflight(SpaOrigin));
        Assert.Equal(HttpStatusCode.NoContent, preflight.StatusCode);
        Assert.Equal(SpaOrigin, preflight.Headers.GetValues("Access-Control-Allow-Origin").Single());
        var allowedHeaders = string.Join(",", preflight.Headers.GetValues("Access-Control-Allow-Headers")).ToUpperInvariant();
        foreach (var header in new[] { "AUTHORIZATION", "CONTENT-TYPE", "IDEMPOTENCY-KEY", "X-CORRELATION-ID" })
        {
            Assert.Contains(header, allowedHeaders, StringComparison.Ordinal);
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/mock-users");
        request.Headers.Add("Origin", SpaOrigin);
        var actual = await client.SendAsync(request);
        Assert.Equal("X-Correlation-ID", actual.Headers.GetValues("Access-Control-Expose-Headers").Single());

        var foreign = await client.SendAsync(Preflight("https://evil.example.test"));
        Assert.False(foreign.Headers.Contains("Access-Control-Allow-Origin"));
    }

    private static HttpRequestMessage Preflight(string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/claims");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "authorization,content-type,idempotency-key,x-correlation-id");
        return request;
    }
}
