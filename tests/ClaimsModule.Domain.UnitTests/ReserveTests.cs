using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Events;
using ClaimsModule.Domain.Reserves.Services;
using ClaimsModule.Domain.Shared;
using static ClaimsModule.Domain.UnitTests.TestData;

namespace ClaimsModule.Domain.UnitTests;

public class ReserveTests
{
    private readonly ReservingService _service = new();
    private readonly Claim _claim = OpenClaim();
    private readonly List<ReserveComponent> _components = [];

    [Fact]
    public void Add_within_auto_authority_is_auto_approved_and_updates_balance()
    {
        var result = Submit(ReserveComponentType.Indemnity, ReserveTransactionType.Add, 10_000m);

        Assert.True(result.IsNewComponent);
        Assert.Equal(ApprovalStatus.AutoApproved, result.Transaction.ApprovalStatus);
        Assert.Equal(new Money(10_000m), result.Component.CurrentAmount);
        Assert.Equal((Money.Zero, new Money(10_000m)), (result.Transaction.PreviousBalance!.Value, result.Transaction.NewBalance!.Value));
        Assert.Equal(Now, result.Transaction.ApprovedAt);
        Assert.Equal($"Reserve:{result.Component.Id}:Change:1", result.Transaction.IdempotencyKey.Value);
        Assert.Single(result.Component.DomainEvents.OfType<IGlPostingRequired>());
        Assert.True(_claim.HasUnsavedChanges);
    }

    [Fact]
    public void Add_above_auto_authority_is_pending_and_does_not_change_balance()
    {
        var result = Submit(ReserveComponentType.Indemnity, ReserveTransactionType.Add, 10_000.01m);

        Assert.Equal(ApprovalStatus.PendingApproval, result.Transaction.ApprovalStatus);
        Assert.Equal(AuthorityLevel.Supervisor, result.Transaction.RequiredAuthority);
        Assert.Equal(Money.Zero, result.Component.CurrentAmount);
        Assert.Null(result.Transaction.NewBalance);
        Assert.Empty(result.Component.DomainEvents.OfType<IGlPostingRequired>());
    }

    [Fact]
    public void Adjust_sets_target_balance_and_reverse_zeroes_it()
    {
        Submit(ReserveComponentType.Expense, ReserveTransactionType.Add, 5_000m);

        var adjust = Submit(ReserveComponentType.Expense, ReserveTransactionType.Adjust, 2_000m);
        Assert.Equal(new Money(-3_000m), adjust.Transaction.Amount);
        Assert.Equal(new Money(2_000m), adjust.Component.CurrentAmount);

        var reverse = Submit(ReserveComponentType.Expense, ReserveTransactionType.Reverse, null);
        Assert.Equal(new Money(-2_000m), reverse.Transaction.Amount);
        Assert.Equal(Money.Zero, reverse.Component.CurrentAmount);
        Assert.Equal([1, 2, 3], reverse.Component.Transactions.Select(t => t.ChangeSequence));
    }

    [Theory]
    [InlineData(ReserveTransactionType.Add, 0)]
    [InlineData(ReserveTransactionType.Add, -5)]
    [InlineData(ReserveTransactionType.Adjust, null)]
    public void Request_amount_must_be_positive(ReserveTransactionType type, int? amount)
    {
        var ex = Assert.Throws<DomainException>(() => Submit(ReserveComponentType.Indemnity, type, amount));

        Assert.Equal(("BR-R-01", ReserveRules.AmountMustBePositive), (ex.Code, ex.Message));
    }

    [Fact]
    public void Adjust_to_the_current_balance_and_reverse_of_zero_balance_are_rejected()
    {
        Submit(ReserveComponentType.Indemnity, ReserveTransactionType.Add, 1_000m);

        Assert.Equal("RESERVE_NO_CHANGE", Assert.Throws<DomainException>(() => Submit(ReserveComponentType.Indemnity, ReserveTransactionType.Adjust, 1_000m)).Code);
        Assert.Equal("RESERVE_NO_CHANGE", Assert.Throws<DomainException>(() => Submit(ReserveComponentType.Expense, ReserveTransactionType.Reverse, null)).Code);
    }

    [Fact]
    public void Subrogation_uses_the_inverse_sign()
    {
        var add = Submit(ReserveComponentType.SubrogationRecoverable, ReserveTransactionType.Add, 8_000m);
        Assert.Equal(new Money(-8_000m), add.Component.CurrentAmount);

        var adjust = Submit(ReserveComponentType.SubrogationRecoverable, ReserveTransactionType.Adjust, 3_000m);
        Assert.Equal((new Money(5_000m), new Money(-3_000m)), (adjust.Transaction.Amount, adjust.Component.CurrentAmount));

        Assert.Equal(Money.Zero, Submit(ReserveComponentType.SubrogationRecoverable, ReserveTransactionType.Reverse, null).Component.CurrentAmount);
    }

    [Fact]
    public void Approval_requires_sufficient_authority_and_rejects_self_approval()
    {
        var pending = Submit(ReserveComponentType.Indemnity, ReserveTransactionType.Add, 150_000m, Supervisor);
        var txId = pending.Transaction.Id;

        Assert.Equal("BR-R-03", Assert.Throws<DomainException>(() => _service.Approve(_claim, _components, txId, Supervisor, Now)).Code);
        Assert.Equal("BR-R-02", Assert.Throws<DomainException>(() => _service.Approve(_claim, _components, txId, new Actor(Guid.NewGuid(), UserRole.Supervisor), Now)).Code);
        Assert.Equal("BR-R-02", Assert.Throws<DomainException>(() => _service.Approve(_claim, _components, txId, OtherHandler, Now)).Code);

        _service.Approve(_claim, _components, txId, Manager, Now);

        Assert.Equal((ApprovalStatus.Approved, Manager.UserId), (pending.Transaction.ApprovalStatus, pending.Transaction.ApprovedByUserId!.Value));
        Assert.Equal(new Money(150_000m), pending.Component.CurrentAmount);
        Assert.Single(pending.Component.DomainEvents.OfType<ReserveTransactionApproved>());
    }

    [Fact]
    public void Rejected_transaction_stays_in_history_and_a_new_one_can_be_submitted()
    {
        var pending = Submit(ReserveComponentType.Indemnity, ReserveTransactionType.Add, 50_000m);

        _service.Reject(_claim, _components, pending.Transaction.Id, Supervisor, "Too high", Now);
        var resubmitted = Submit(ReserveComponentType.Indemnity, ReserveTransactionType.Add, 9_000m);

        Assert.Equal((ApprovalStatus.Rejected, PostingStatus.Cancelled), (pending.Transaction.ApprovalStatus, pending.Transaction.PostingStatus));
        Assert.Equal(2, resubmitted.Component.Transactions.Count);
        Assert.Equal(new Money(9_000m), resubmitted.Component.CurrentAmount);
    }

    [Fact]
    public void Only_the_submitter_can_retract_a_pending_transaction()
    {
        var pending = Submit(ReserveComponentType.Indemnity, ReserveTransactionType.Add, 50_000m);

        Assert.Throws<DomainAuthorizationException>(() => _service.Retract(_claim, _components, pending.Transaction.Id, OtherHandler, Now));
        _service.Retract(_claim, _components, pending.Transaction.Id, Handler, Now);

        Assert.Equal(ApprovalStatus.Cancelled, pending.Transaction.ApprovalStatus);
        Assert.Throws<DomainException>(() => _service.Approve(_claim, _components, pending.Transaction.Id, Supervisor, Now));
    }

    [Fact]
    public void Exceeding_aggregate_limit_forces_approval_and_needs_manager_override()
    {
        Submit(ReserveComponentType.Indemnity, ReserveTransactionType.Add, 9_998_000m, Supervisor);
        _service.Approve(_claim, _components, _components[0].Transactions.Single().Id, Manager, Now);

        var small = Submit(ReserveComponentType.ALAE, ReserveTransactionType.Add, 5_000m);
        Assert.Equal("BR-R-05", Assert.Single(small.Warnings).RuleCode);
        Assert.Equal(ApprovalStatus.PendingApproval, small.Transaction.ApprovalStatus);
        Assert.Equal("BR-R-05", Assert.Throws<DomainException>(() => _service.Approve(_claim, _components, small.Transaction.Id, Supervisor, Now)).Code);

        _claim.GrantReserveLimitOverride(Manager, Now);
        _service.Approve(_claim, _components, small.Transaction.Id, Supervisor, Now);
        Assert.Equal(ApprovalStatus.Approved, small.Transaction.ApprovalStatus);
    }

    [Fact]
    public void Gl_posting_is_idempotent()
    {
        var result = Submit(ReserveComponentType.Indemnity, ReserveTransactionType.Add, 1_000m);
        result.Component.DequeueDomainEvents();

        Assert.True(result.Component.MarkPosted(result.Transaction.Id, "job-1", Now));
        Assert.False(result.Component.MarkPosted(result.Transaction.Id, "job-2", Now));
        Assert.False(result.Component.MarkPostingFailed(result.Transaction.Id, "job-3", "boom", Now));

        Assert.Equal((PostingStatus.Posted, "job-1"), (result.Transaction.PostingStatus, result.Transaction.PostingJobId));
        Assert.Single(result.Component.DomainEvents.OfType<ReserveTransactionPosted>());
    }

    [Fact]
    public void Only_failed_postings_can_be_retried()
    {
        var result = Submit(ReserveComponentType.Indemnity, ReserveTransactionType.Add, 1_000m);
        Assert.Equal("POSTING_NOT_FAILED", Assert.Throws<DomainException>(() => result.Component.RetryPosting(result.Transaction.Id, Handler, null, Now)).Code);

        result.Component.MarkPostingFailed(result.Transaction.Id, "job-1", "GL unavailable", Now);
        result.Component.DequeueDomainEvents();
        result.Component.RetryPosting(result.Transaction.Id, Handler, "GL unavailable", Now);

        Assert.Equal(PostingStatus.Pending, result.Transaction.PostingStatus);
        var retried = Assert.Single(result.Component.DomainEvents.OfType<ReserveTransactionPostingRetried>());
        Assert.Equal("GL unavailable", retried.PreviousFailureReason);
        Assert.Equal("POSTING_NOT_FAILED", Assert.Throws<DomainException>(() => result.Component.RetryPosting(result.Transaction.Id, Handler, null, Now)).Code);
    }

    [Fact]
    public void Pending_transactions_cannot_be_posted()
    {
        var pending = Submit(ReserveComponentType.Indemnity, ReserveTransactionType.Add, 50_000m);

        Assert.Throws<DomainException>(() => pending.Component.MarkPosted(pending.Transaction.Id, "job", Now));
    }

    [Fact]
    public void Reserve_position_summarises_all_components()
    {
        Submit(ReserveComponentType.Indemnity, ReserveTransactionType.Add, 1_000m);
        Submit(ReserveComponentType.SubrogationRecoverable, ReserveTransactionType.Add, 400m);
        Submit(ReserveComponentType.Expense, ReserveTransactionType.Add, 20_000m);

        var position = ReservePosition.For(_claim.Id, _components);

        Assert.True(position.HasAnyTransaction && position.HasPendingApproval && position.HasApprovedTransaction && position.HasNonZeroBalance);
        Assert.Equal(new Money(600m), position.NetTotal);
    }

    [Fact]
    public void Reserves_require_a_linked_policy_and_an_active_claim()
    {
        var noPolicy = DraftClaim(withPolicy: false);
        Assert.Equal("BR-C-06", Assert.Throws<DomainException>(() =>
            _service.Submit(noPolicy, [], ReserveComponentType.Indemnity, ReserveTransactionType.Add, 100m, "r", Handler, Now)).Code);

        _claim.Close(Handler, ReservePosition.Empty, [], "Done", false, Now);
        Assert.Equal("RESERVE_CLAIM_STATUS", Assert.Throws<DomainException>(() => Submit(ReserveComponentType.Indemnity, ReserveTransactionType.Add, 100m)).Code);
    }

    private ReserveSubmission Submit(ReserveComponentType component, ReserveTransactionType type, decimal? amount, Actor? submitter = null)
    {
        var result = _service.Submit(_claim, _components, component, type, amount, "Reserve change", submitter ?? Handler, Now);
        if (result.IsNewComponent)
        {
            _components.Add(result.Component);
        }

        return result;
    }
}
