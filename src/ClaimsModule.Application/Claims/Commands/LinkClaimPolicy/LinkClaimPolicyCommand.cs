using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Claims.Dtos;

namespace ClaimsModule.Application.Claims.Commands.LinkClaimPolicy;

public sealed record LinkClaimPolicyCommand(Guid ClaimId, Guid PolicyId) : ICommand<IReadOnlyList<ValidationIssueDto>>;
