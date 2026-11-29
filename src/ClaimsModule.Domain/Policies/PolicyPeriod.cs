using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Policies;

public sealed record PolicyPeriod
{
    public PolicyPeriod(DateOnly effectiveDate, DateOnly expirationDate)
    {
        if (expirationDate < effectiveDate)
        {
            throw new DomainException("POLICY_PERIOD", "ExpirationDate", "Policy expiration date cannot be before its effective date.");
        }

        EffectiveDate = effectiveDate;
        ExpirationDate = expirationDate;
    }

    public DateOnly EffectiveDate { get; }

    public DateOnly ExpirationDate { get; }

    public bool Covers(DateTimeOffset lossDate)
    {
        var lossDay = DateOnly.FromDateTime(lossDate.DateTime);
        return lossDay >= EffectiveDate && lossDay <= ExpirationDate;
    }
}
