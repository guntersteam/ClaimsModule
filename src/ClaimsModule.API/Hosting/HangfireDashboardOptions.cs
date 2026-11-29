namespace ClaimsModule.API.Hosting;

public sealed class HangfireDashboardOptions
{
    public const string SectionName = "Hangfire";

    public bool DashboardEnabled { get; init; }

    public string? DashboardUsername { get; init; }

    public string? DashboardPassword { get; init; }
}
