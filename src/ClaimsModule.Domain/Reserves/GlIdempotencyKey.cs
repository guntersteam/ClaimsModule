using System.Globalization;

namespace ClaimsModule.Domain.Reserves;

public sealed record GlIdempotencyKey(string Value)
{
    public const int MaxLength = 200;

    public static GlIdempotencyKey For(Guid reserveComponentId, int changeSequence) =>
        new(string.Create(CultureInfo.InvariantCulture, $"Reserve:{reserveComponentId}:Change:{changeSequence}"));

    public override string ToString() => Value;
}
