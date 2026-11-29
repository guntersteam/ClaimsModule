using ClaimsModule.Application.Abstractions.Messaging;

namespace ClaimsModule.Application.BackgroundProcessing.Commands.RecoverPendingGlPostings;

// Decision P3-2: re-enqueue effective postings left Pending (lost enqueue after commit). Never touches Failed postings.
public sealed record RecoverPendingGlPostingsCommand(TimeSpan Threshold) : ICommand<int>;
