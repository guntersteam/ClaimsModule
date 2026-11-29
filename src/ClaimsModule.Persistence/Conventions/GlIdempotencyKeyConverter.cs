using ClaimsModule.Domain.Reserves;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ClaimsModule.Persistence.Conventions;

internal sealed class GlIdempotencyKeyConverter() : ValueConverter<GlIdempotencyKey, string>(key => key.Value, value => new GlIdempotencyKey(value));
