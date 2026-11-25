using System.Globalization;

namespace ClaimsModule.Domain.Claims;

public sealed record ClaimNumber(string Value)
{
    public const int MaxSequence = 9_999_999;

    public static ClaimNumber Create(int year, long sequence)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(year, 1000);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(year, 9999);
        ArgumentOutOfRangeException.ThrowIfLessThan(sequence, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(sequence, MaxSequence);

        return new ClaimNumber(string.Create(CultureInfo.InvariantCulture, $"CLM-{year:D4}-{sequence:D7}"));
    }
}
