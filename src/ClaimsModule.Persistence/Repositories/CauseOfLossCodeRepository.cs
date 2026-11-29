using ClaimsModule.Domain.ReferenceData;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence.Repositories;

internal sealed class CauseOfLossCodeRepository(ClaimsDbContext context) : ICauseOfLossCodeRepository
{
    public Task<CauseOfLossCode?> GetByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(code);
        var normalized = code.Trim().ToUpperInvariant();
        return context.CauseOfLossCodes.FirstOrDefaultAsync(c => c.Code == normalized, cancellationToken);
    }
}
