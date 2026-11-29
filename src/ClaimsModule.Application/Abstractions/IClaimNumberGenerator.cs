using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Application.Abstractions;

public interface IClaimNumberGenerator
{
    Task<ClaimNumber> NextAsync(Guid organisationId, int year, CancellationToken cancellationToken = default);
}
