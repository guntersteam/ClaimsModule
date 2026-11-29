namespace ClaimsModule.API.Hosting;

public sealed class CorsSettings
{
    public const string SectionName = "Cors";
    public const string PolicyName = "ClaimsSpa";

    public string[] AllowedOrigins { get; init; } = [];

    public string[] NormalisedOrigins() =>
        AllowedOrigins.Where(o => !string.IsNullOrWhiteSpace(o)).Select(o => o.Trim().TrimEnd('/')).ToArray();
}
