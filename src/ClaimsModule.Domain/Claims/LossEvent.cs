using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Domain.Claims;

public sealed record LossDetails(
    DateTimeOffset LossDate,
    string LossDescription,
    string? LossLocation,
    string CauseOfLossCode,
    Money? EstimatedLossAmount,
    string? PoliceReportNumber);

public sealed class LossEvent : Entity
{
    public const int MinDescriptionLength = 20;
    public const int MaxLocationLength = 500;
    public const int MaxCauseOfLossCodeLength = 50;
    public const int MaxPoliceReportNumberLength = 100;

    private LossEvent()
    {
    }

    internal LossEvent(Guid claimId, Guid organisationId, LossDetails details, DateTimeOffset reportDate)
        : base(SequentialGuid.NewGuid())
    {
        ClaimId = claimId;
        OrganisationId = organisationId;
        LossDate = details.LossDate;
        LossDescription = details.LossDescription.Trim();
        LossLocation = string.IsNullOrWhiteSpace(details.LossLocation) ? null : details.LossLocation.Trim();
        CauseOfLossCode = details.CauseOfLossCode.Trim().ToUpperInvariant();
        EstimatedLossAmount = details.EstimatedLossAmount;
        ReportDate = reportDate;
        PoliceReportNumber = string.IsNullOrWhiteSpace(details.PoliceReportNumber) ? null : details.PoliceReportNumber.Trim();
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

    internal static List<DomainError> Validate(LossDetails details, DateTimeOffset now)
    {
        var errors = new List<DomainError>();

        if (details.LossDate > now)
        {
            errors.Add(ClaimRules.LossDateInFuture.ToError());
        }

        if (string.IsNullOrWhiteSpace(details.LossDescription) || details.LossDescription.Trim().Length < MinDescriptionLength)
        {
            errors.Add(ClaimRules.LossDescriptionTooShort.ToError());
        }

        if (string.IsNullOrWhiteSpace(details.CauseOfLossCode) || details.CauseOfLossCode.Trim().Length > MaxCauseOfLossCodeLength)
        {
            errors.Add(ClaimRules.CauseOfLossInvalid.ToError());
        }

        if (details.LossLocation is { Length: > MaxLocationLength })
        {
            errors.Add(new DomainError("LOSS_LOCATION", "LossLocation", $"Loss location must be at most {MaxLocationLength} characters."));
        }

        if (details.PoliceReportNumber is { Length: > MaxPoliceReportNumberLength })
        {
            errors.Add(new DomainError("POLICE_REPORT", "PoliceReportNumber", $"Police report number must be at most {MaxPoliceReportNumberLength} characters."));
        }

        if (details.EstimatedLossAmount is { IsNegative: true })
        {
            errors.Add(new DomainError("ESTIMATED_LOSS", "EstimatedLossAmount", "Estimated loss amount cannot be negative."));
        }

        return errors;
    }
}
