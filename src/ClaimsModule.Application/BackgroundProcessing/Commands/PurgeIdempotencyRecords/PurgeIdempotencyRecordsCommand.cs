using ClaimsModule.Application.Abstractions.Messaging;

namespace ClaimsModule.Application.BackgroundProcessing.Commands.PurgeIdempotencyRecords;

public sealed record PurgeIdempotencyRecordsCommand(TimeSpan Retention) : ICommand<int>;
