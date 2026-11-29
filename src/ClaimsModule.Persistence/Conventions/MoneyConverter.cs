using ClaimsModule.Domain.Shared;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ClaimsModule.Persistence.Conventions;

internal sealed class MoneyConverter() : ValueConverter<Money, decimal>(money => money.Amount, value => new Money(value));
