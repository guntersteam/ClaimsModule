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

/// <summary>Reference data identifying the peril that caused a loss (§5.6, §9.9). Global, not tenant-scoped (Q-34).</summary>
public sealed class CauseOfLossCode : AggregateRoot
{
    private CauseOfLossCode()
    {
    }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public PerilCategory PerilCategory { get; private set; }

    public bool IsActive { get; private set; }

    public int SortOrder { get; private set; }
}

public interface ICauseOfLossCodeRepository
{
    Task<CauseOfLossCode?> GetByCodeAsync(string code, CancellationToken cancellationToken = default);
}
