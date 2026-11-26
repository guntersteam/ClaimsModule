using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.ReferenceData;

public enum PerilCategory
{
    Property,
    Auto,
    Liability,
    Weather,
    Equipment,
    Crime,
    General,
}

public sealed class CauseOfLossCode : AggregateRoot
{
    private CauseOfLossCode()
    {
    }

    private CauseOfLossCode(Guid id, string code, string name, PerilCategory perilCategory, bool isActive, int sortOrder)
        : base(id)
    {
        Code = code;
        Name = name;
        PerilCategory = perilCategory;
        IsActive = isActive;
        SortOrder = sortOrder;
    }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public PerilCategory PerilCategory { get; private set; }

    public bool IsActive { get; private set; }

    public int SortOrder { get; private set; }

    public static CauseOfLossCode Create(Guid id, string code, string name, PerilCategory perilCategory, bool isActive, int sortOrder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        return new CauseOfLossCode(id, code.Trim().ToUpperInvariant(), name.Trim(), perilCategory, isActive, sortOrder);
    }
}

public interface ICauseOfLossCodeRepository
{
    Task<CauseOfLossCode?> GetByCodeAsync(string code, CancellationToken cancellationToken = default);
}
