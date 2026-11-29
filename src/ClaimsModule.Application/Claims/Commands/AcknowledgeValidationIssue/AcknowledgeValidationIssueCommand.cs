using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Claims.Dtos;

namespace ClaimsModule.Application.Claims.Commands.AcknowledgeValidationIssue;

public sealed record AcknowledgeValidationIssueCommand(Guid ClaimId, Guid IssueId) : ICommand<IReadOnlyList<ValidationIssueDto>>;
