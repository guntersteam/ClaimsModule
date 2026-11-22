using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Domain.Claims;

/// <summary>The incident that caused the loss (§9.2). Part of the Claim aggregate (1:1).</summary>
public sealed class LossEvent : Entity
{
    private LossEvent()
    {
    }

    public Guid ClaimId { get; private set; }

    public Guid OrganisationId { get; private set; }

    public DateTimeOffset LossDate { get; private set; }

    public string LossDescription { get; private set; } = string.Empty;

    public string? LossLocation { get; private set; }

    public string CauseOfLossCode { get; private set; } = string.Empty;

    public Money? EstimatedLossAmount { get; private set; }

    public DateTimeOffset ReportDate { get; private set; }

    public string? PoliceReportNumber { get; private set; }
}
