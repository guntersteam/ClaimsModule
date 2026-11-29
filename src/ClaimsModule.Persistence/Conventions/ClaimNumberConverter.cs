using ClaimsModule.Domain.Claims;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ClaimsModule.Persistence.Conventions;

internal sealed class ClaimNumberConverter() : ValueConverter<ClaimNumber, string>(number => number.Value, value => new ClaimNumber(value));
