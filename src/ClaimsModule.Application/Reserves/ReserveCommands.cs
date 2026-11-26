using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Claims;
using ClaimsModule.Application.Common;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Services;
using FluentValidation;

namespace ClaimsModule.Application.Reserves;

public sealed record ReserveTransactionResult(ReserveTransactionDto Transaction, IReadOnlyList<WarningDto> Warnings);

// [S] §6.1–6.3, §10.2 POST /api/claims/{id}/reserves.
public sealed record SubmitReserveTransactionCommand(
    Guid ClaimId,
    ReserveComponentType Component,
    ReserveTransactionType TransactionType,
    decimal? Amount,
    string? ChangeReason) : ICommand<ReserveTransactionResult>;

public sealed class SubmitReserveTransactionCommandValidator : AbstractValidator<SubmitReserveTransactionCommand>
{
    public SubmitReserveTransactionCommandValidator()
    {
        RuleFor(c => c.Component).IsInEnum().WithMessage("Invalid reserve component type.");
        RuleFor(c => c.TransactionType).IsInEnum().WithMessage("Invalid reserve transaction type.");
        RuleFor(c => c.Amount)
            .NotNull().WithMessage(ReserveRules.AmountMustBePositive)
            .GreaterThan(0m).WithMessage(ReserveRules.AmountMustBePositive)
            .PrecisionScale(19, 4, ignoreTrailingZeros: true)
            .When(c => c.TransactionType != ReserveTransactionType.Reverse);
        RuleFor(c => c.Amount)
            .Null().WithMessage("A Reverse transaction must not specify an amount.")
            .When(c => c.TransactionType == ReserveTransactionType.Reverse);
        RuleFor(c => c.ChangeReason).NotEmpty().MaximumLength(ReserveTransaction.MaxChangeReasonLength);
    }
}

public sealed class SubmitReserveTransactionCommandHandler(
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    ClaimWorkspace workspace,
    IReserveComponentRepository reserveComponents,
    ReservingService reservingService,
    IUnitOfWork unitOfWork) : ICommandHandler<SubmitReserveTransactionCommand, ReserveTransactionResult>
{
    public async Task<ReserveTransactionResult> Handle(SubmitReserveTransactionCommand command, CancellationToken cancellationToken)
    {
        var actor = currentUser.RequireActor();
        var now = timeProvider.GetUtcNow();
        var claim = await workspace.LoadClaimAsync(command.ClaimId, cancellationToken);
        var components = await workspace.LoadReservesAsync(claim.Id, cancellationToken);

        var submission = reservingService.Submit(claim, components, command.Component, command.TransactionType, command.Amount, command.ChangeReason, actor, now);
        if (submission.IsNewComponent)
        {
            reserveComponents.Add(submission.Component);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new ReserveTransactionResult(
            submission.Transaction.ToDto(submission.Component.Component, now),
            submission.Warnings.Select(w => new WarningDto(w.RuleCode, w.Field, w.Message)).ToList());
    }
}

public enum ReserveDecision
{
    Approve,
    Reject,
    Retract,
}

// [S] §6.4, §10.2 approve / reject / retract, BR-R-02..05.
public sealed record DecideReserveTransactionCommand(Guid ClaimId, Guid TransactionId, ReserveDecision Decision, string? Reason)
    : ICommand<ReserveTransactionDto>;

public sealed class DecideReserveTransactionCommandValidator : AbstractValidator<DecideReserveTransactionCommand>
{
    public DecideReserveTransactionCommandValidator()
    {
        RuleFor(c => c.Decision).IsInEnum();
        RuleFor(c => c.Reason)
            .NotEmpty().WithMessage("A rejection reason is required.")
            .MaximumLength(ReserveTransaction.MaxRejectionReasonLength)
            .OverridePropertyName("RejectionReason")
            .When(c => c.Decision == ReserveDecision.Reject);
    }
}

public sealed class DecideReserveTransactionCommandHandler(
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    ClaimWorkspace workspace,
    ReservingService reservingService,
    IUnitOfWork unitOfWork) : ICommandHandler<DecideReserveTransactionCommand, ReserveTransactionDto>
{
    public async Task<ReserveTransactionDto> Handle(DecideReserveTransactionCommand command, CancellationToken cancellationToken)
    {
        var actor = currentUser.RequireActor();
        var now = timeProvider.GetUtcNow();
        var claim = await workspace.LoadClaimAsync(command.ClaimId, cancellationToken);
        var components = await workspace.LoadReservesAsync(claim.Id, cancellationToken);

        switch (command.Decision)
        {
            case ReserveDecision.Approve:
                reservingService.Approve(claim, components, command.TransactionId, actor, now);
                break;
            case ReserveDecision.Reject:
                reservingService.Reject(claim, components, command.TransactionId, actor, command.Reason, now);
                break;
            case ReserveDecision.Retract:
                reservingService.Retract(claim, components, command.TransactionId, actor, now);
                break;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(components, command.TransactionId, now);
    }

    internal static ReserveTransactionDto ToDto(IEnumerable<ReserveComponent> components, Guid transactionId, DateTimeOffset submittedAtFallback)
    {
        var component = components.Single(c => c.ContainsTransaction(transactionId));
        return component.GetTransaction(transactionId).ToDto(component.Component, submittedAtFallback);
    }
}

// [S] §11.3 "retry button for Failed" (decisions P3-4, P3-5): any role; Failed postings only.
public sealed record RetryReservePostingCommand(Guid ClaimId, Guid TransactionId) : ICommand<ReserveTransactionDto>;

public sealed class RetryReservePostingCommandHandler(
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    ClaimWorkspace workspace,
    IClaimQueries claimQueries,
    IUnitOfWork unitOfWork) : ICommandHandler<RetryReservePostingCommand, ReserveTransactionDto>
{
    public async Task<ReserveTransactionDto> Handle(RetryReservePostingCommand command, CancellationToken cancellationToken)
    {
        var actor = currentUser.RequireActor();
        var now = timeProvider.GetUtcNow();
        var claim = await workspace.LoadClaimAsync(command.ClaimId, cancellationToken);
        var components = await workspace.LoadReservesAsync(claim.Id, cancellationToken);
        var component = components.SingleOrDefault(c => c.ContainsTransaction(command.TransactionId))
            ?? throw new DomainEntityNotFoundException(nameof(ReserveTransaction), command.TransactionId);

        var previousFailure = await claimQueries.GetLastPostingFailureReasonAsync(command.TransactionId, cancellationToken);
        component.RetryPosting(command.TransactionId, actor, previousFailure, now);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DecideReserveTransactionCommandHandler.ToDto(components, command.TransactionId, now);
    }
}

// [S] §10.2 GET /api/claims/{id}/reserves.
public sealed record GetClaimReservesQuery(Guid ClaimId) : IQuery<ClaimReservesDto>;

public sealed class GetClaimReservesQueryHandler(IClaimQueries queries) : IQueryHandler<GetClaimReservesQuery, ClaimReservesDto>
{
    public async Task<ClaimReservesDto> Handle(GetClaimReservesQuery query, CancellationToken cancellationToken)
    {
        if (!await queries.ExistsAsync(query.ClaimId, cancellationToken))
        {
            throw new NotFoundException(nameof(Claim), query.ClaimId);
        }

        return await queries.GetReservesAsync(query.ClaimId, cancellationToken);
    }
}
