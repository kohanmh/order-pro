using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.DiscountRecovery;
using OrderPro.Modules.Ordering.Application.Orders.Commands.RetryDiscountCommitIssue;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class DiscountCommitRecoveryTests
{
    private static readonly Guid MessageId = Guid.NewGuid();
    private static readonly Guid OrderId = Guid.NewGuid();
    private static readonly Guid ReservationId = Guid.NewGuid();

    [Fact]
    public async Task Committed_reservation_requeues_the_same_message_without_another_commit()
    {
        var store = new FakeRecoveryStore();
        var engagement = new FakeEngagement(EngagementReservationRecoveryState.Committed);

        Result result = await Retry(store, engagement);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, engagement.CommitCalls);
        Assert.Equal(1, store.RequeueCalls);
        Assert.Equal(MessageId, store.RequeuedMessageId);
    }

    [Fact]
    public async Task Reserved_discount_commits_once_then_requeues_the_original_message()
    {
        var store = new FakeRecoveryStore();
        var engagement = new FakeEngagement(EngagementReservationRecoveryState.Reserved);

        Result result = await Retry(store, engagement);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, engagement.CommitCalls);
        Assert.Equal(EngagementReservationRecoveryState.Committed, engagement.State);
        Assert.Equal(1, store.RequeueCalls);
    }

    [Fact]
    public async Task Lost_commit_response_checks_durable_state_before_requeue()
    {
        var store = new FakeRecoveryStore();
        var engagement = new FakeEngagement(EngagementReservationRecoveryState.Reserved)
        {
            ThrowAfterCommit = true
        };

        Result result = await Retry(store, engagement);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, engagement.CommitCalls);
        Assert.Equal(1, store.RequeueCalls);
    }

    [Theory]
    [InlineData(EngagementReservationRecoveryState.Expired)]
    [InlineData(EngagementReservationRecoveryState.Released)]
    [InlineData(EngagementReservationRecoveryState.Missing)]
    [InlineData(EngagementReservationRecoveryState.OrderMismatch)]
    [InlineData(EngagementReservationRecoveryState.IdempotencyConflict)]
    public async Task Invalid_reservation_requires_review_without_requeue(
        EngagementReservationRecoveryState state)
    {
        var store = new FakeRecoveryStore();
        var engagement = new FakeEngagement(state);

        Result result = await Retry(store, engagement);

        Assert.True(result.IsFailure);
        Assert.Equal("Ordering.DiscountRecoveryRequiresReview", result.Error.Code);
        Assert.Equal(0, engagement.CommitCalls);
        Assert.Equal(0, store.RequeueCalls);
    }

    [Fact]
    public async Task Unconfirmed_commit_keeps_the_message_dead_lettered()
    {
        var store = new FakeRecoveryStore();
        var engagement = new FakeEngagement(EngagementReservationRecoveryState.Reserved)
        {
            CommitFailsTransiently = true
        };

        Result result = await Retry(store, engagement);

        Assert.True(result.IsFailure);
        Assert.Equal("Ordering.DiscountRecoveryCommitPending", result.Error.Code);
        Assert.Equal(0, store.RequeueCalls);
    }

    [Fact]
    public async Task Mismatched_or_processed_message_cannot_be_requeued()
    {
        var store = new FakeRecoveryStore { StoredReservationId = Guid.NewGuid() };
        var engagement = new FakeEngagement(EngagementReservationRecoveryState.Committed);
        Result mismatch = await Retry(store, engagement);
        Assert.Equal("Ordering.DiscountRecoveryScopeChanged", mismatch.Error.Code);

        store.StoredReservationId = ReservationId;
        store.Processed = true;
        Result processed = await Retry(store, engagement);
        Assert.Equal("Ordering.DiscountRecoveryScopeChanged", processed.Error.Code);
        Assert.Equal(0, store.RequeueCalls);
    }

    [Fact]
    public async Task Concurrent_retries_requeue_only_once()
    {
        var store = new FakeRecoveryStore();
        var engagement = new FakeEngagement(EngagementReservationRecoveryState.Committed);

        Result[] results = await Task.WhenAll(Retry(store, engagement), Retry(store, engagement));

        Assert.Single(results, result => result.IsSuccess);
        Assert.Equal(1, store.RequeueCalls);
        Assert.Equal(0, engagement.CommitCalls);
    }

    private static Task<Result> Retry(FakeRecoveryStore store, FakeEngagement engagement) =>
        new RetryDiscountCommitIssueCommandHandler(store, engagement).Handle(
            new RetryDiscountCommitIssueCommand(MessageId, OrderId, ReservationId),
            CancellationToken.None);

    private sealed class FakeRecoveryStore : IDiscountCommitRecoveryStore
    {
        private int requeued;
        public Guid StoredReservationId { get; set; } = ReservationId;
        public bool Processed { get; set; }
        public int RequeueCalls => Volatile.Read(ref requeued);
        public Guid RequeuedMessageId { get; private set; }

        public Task<DiscountCommitRecoveryMessage?> FindDeadLetterAsync(
            Guid outboxMessageId, CancellationToken cancellationToken) =>
            Task.FromResult<DiscountCommitRecoveryMessage?>(
                Processed || RequeueCalls != 0 || outboxMessageId != MessageId
                    ? null
                    : new DiscountCommitRecoveryMessage(OrderId, StoredReservationId));

        public Task<bool> TryRequeueAsync(Guid outboxMessageId, Guid orderId,
            Guid reservationId, CancellationToken cancellationToken)
        {
            if (outboxMessageId != MessageId || orderId != OrderId || reservationId != StoredReservationId)
            {
                return Task.FromResult(false);
            }

            bool changed = Interlocked.CompareExchange(ref requeued, 1, 0) == 0;
            if (changed)
            {
                RequeuedMessageId = outboxMessageId;
            }
            return Task.FromResult(changed);
        }
    }

    private sealed class FakeEngagement(EngagementReservationRecoveryState state) : IEngagementPricingApi, IEngagementReservationApi
    {
        public EngagementReservationRecoveryState State { get; private set; } = state;
        public bool ThrowAfterCommit { get; init; }
        public bool CommitFailsTransiently { get; init; }
        public int CommitCalls { get; private set; }

        public Task<EngagementReservationRecoveryStatus> GetReservationRecoveryStatusAsync(
            Guid reservationId, Guid orderId, CancellationToken cancellationToken = default)
        {
            Assert.Equal(ReservationId, reservationId);
            Assert.Equal(OrderId, orderId);
            return Task.FromResult(new EngagementReservationRecoveryStatus(State));
        }

        public Task<EngagementReservationCommitResult> CommitReservationAsync(
            Guid reservationId, Guid orderId, CancellationToken cancellationToken = default)
        {
            Assert.Equal(ReservationId, reservationId);
            Assert.Equal(OrderId, orderId);
            CommitCalls++;
            if (CommitFailsTransiently)
            {
                return Task.FromResult(new EngagementReservationCommitResult(false, false, "Transient"));
            }

            State = EngagementReservationRecoveryState.Committed;
            if (ThrowAfterCommit)
            {
                throw new TimeoutException();
            }

            return Task.FromResult(new EngagementReservationCommitResult(true, false, null));
        }

        public Task<bool> IsReservationCommittedAsync(Guid reservationId, Guid orderId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(State == EngagementReservationRecoveryState.Committed);

        public Task<EngagementReservationCommitResult> ReleaseReservationAsync(Guid reservationId,
            Guid orderId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<EngagementStaleReservation>> ListStaleReservationsAsync(DateTime olderThanUtc,
            int limit, DateTime? afterExpiresAtUtc = null, Guid? afterReservationId = null,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<EngagementPricePreviewResult>> PreviewProductPricesAsync(
            IReadOnlyList<EngagementPricePreviewItem> items, Guid? customerId,
            IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds,
            Guid? vendorId = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementCartPricingResult> PriceCartAsync(
            Guid? customerId, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<string> couponCodes, IReadOnlyList<EngagementCartPriceLine> previewLines,
            IReadOnlyList<EngagementCartPriceLine> quoteLines, Guid? paymentMethodId = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementCartPricingResult> PreviewCartPricesAsync(
            Guid? customerId, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<EngagementCartPriceLine> lines, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementCartPricingResult> QuoteCartAsync(
            Guid customerId, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<string> couponCodes, IReadOnlyList<EngagementCartPriceLine> lines,
            Guid? paymentMethodId = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementDiscountReservationResult> ReserveDiscountsAsync(
            Guid orderId,
            Guid customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            Guid paymentMethodId,
            IReadOnlyList<string> couponCodes,
            IReadOnlyList<EngagementCartPriceLine> lines,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
