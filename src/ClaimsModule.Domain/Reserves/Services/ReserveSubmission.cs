using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Domain.Reserves.Services;

public sealed record ReserveSubmission(
    ReserveComponent Component,
    bool IsNewComponent,
    ReserveTransaction Transaction,
    IReadOnlyList<ValidationFinding> Warnings);
