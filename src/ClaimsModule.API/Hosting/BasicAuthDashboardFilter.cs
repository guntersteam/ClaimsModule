using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using Hangfire.Dashboard;

namespace ClaimsModule.API.Hosting;

public sealed class BasicAuthDashboardFilter(string username, string password) : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var http = context.GetHttpContext();

        if (AuthenticationHeaderValue.TryParse(http.Request.Headers.Authorization, out var header)
            && string.Equals(header.Scheme, "Basic", StringComparison.OrdinalIgnoreCase)
            && header.Parameter is { } parameter)
        {
            var credentials = Encoding.UTF8.GetString(Convert.FromBase64String(parameter)).Split(':', 2);
            if (credentials.Length == 2 && FixedEquals(credentials[0], username) && FixedEquals(credentials[1], password))
            {
                return true;
            }
        }

        http.Response.Headers.WWWAuthenticate = "Basic realm=\"Claims Hangfire\"";
        return false;
    }

    private static bool FixedEquals(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));
}
