using ClaimsModule.Application.Abstractions.Messaging;

namespace ClaimsModule.Application.BackgroundProcessing.Commands.DetectSlaBreaches;

// Serialised per organisation by a transaction-scoped application lock; de-duplicated against the audit log (24 h).
// The claim row is never touched.
public sealed record DetectSlaBreachesCommand : ICommand<int>;
