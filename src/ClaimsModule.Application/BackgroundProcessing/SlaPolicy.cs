using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Application.BackgroundProcessing;

public static class SlaPolicy
{
    public static readonly TimeSpan BreachAfter = TimeSpan.FromHours(48);
    public static readonly TimeSpan RepeatAfter = TimeSpan.FromHours(24);
    public static readonly ClaimStatus[] MonitoredStatuses = [ClaimStatus.Draft, ClaimStatus.Open];
}
