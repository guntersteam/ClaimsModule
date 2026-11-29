using System.Globalization;
using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Shared;

public readonly record struct Money : IComparable<Money>
{
    public const int Scale = 4;
    public const decimal MaxAbsoluteAmount = 999_999_999_999_999.9999m;

    public Money(decimal amount)
    {
        if (decimal.Round(amount, Scale) != amount)
        {
            throw new DomainException("MONEY_PRECISION", "Amount", $"Monetary amounts support at most {Scale} decimal places.");
        }

        if (Math.Abs(amount) > MaxAbsoluteAmount)
        {
            throw new DomainException("MONEY_RANGE", "Amount", "Monetary amount is out of range.");
        }

        Amount = amount;
    }

    public static Money Zero { get; } = new(0m);

    public decimal Amount { get; }

    public bool IsZero => Amount == 0m;

    public bool IsNegative => Amount < 0m;

    public bool IsPositive => Amount > 0m;

    public static Money operator +(Money left, Money right) => new(left.Amount + right.Amount);

    public static Money operator -(Money left, Money right) => new(left.Amount - right.Amount);

    public static Money operator -(Money value) => new(-value.Amount);

    public static bool operator <(Money left, Money right) => left.Amount < right.Amount;

    public static bool operator >(Money left, Money right) => left.Amount > right.Amount;

    public static bool operator <=(Money left, Money right) => left.Amount <= right.Amount;

    public static bool operator >=(Money left, Money right) => left.Amount >= right.Amount;

    public static Money Sum(IEnumerable<Money> values) => values.Aggregate(Zero, (total, value) => total + value);

    public Money Abs() => new(Math.Abs(Amount));

    public int CompareTo(Money other) => Amount.CompareTo(other.Amount);

    public override string ToString() => Amount.ToString("0.00##", CultureInfo.InvariantCulture);
}
