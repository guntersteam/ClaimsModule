using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Common;

namespace ClaimsModule.Application.BackgroundProcessing.Commands.PurgeIdempotencyRecords;

public sealed class PurgeIdempotencyRecordsCommandHandler(
    IIdempotencyMaintenance maintenance,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : ICommandHandler<PurgeIdempotencyRecordsCommand, int>
{
    public Task<int> Handle(PurgeIdempotencyRecordsCommand command, CancellationToken cancellationToken) =>
        maintenance.PurgeAsync(currentUser.RequireOrganisationId(), timeProvider.GetUtcNow() - command.Retention, cancellationToken);
}
