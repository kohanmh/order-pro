using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Orders.OrderVolumeGiftDecisions;
using OrderPro.Modules.Ordering.Infrastructure.Outbox;

namespace OrderPro.Modules.Ordering.IntegrationTests;

public sealed class DiscountReservationReconciliationTests
{
    private static readonly Guid OrderId = Guid.NewGuid();
    private static readonly Guid ReservationId = Guid.NewGuid();
    private static readonly DateTime At = new(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public async Task Only_orphaned_expired_reservations_are_released(bool orderExists, int releases)
    {
        var engagement = new FakeEngagementApi();
        var orders = new FakeOrders(orderExists);
        var job = new ReconcileDiscountReservationsJob(engagement, orders,
            new FixedClock(), NullLogger<ReconcileDiscountReservationsJob>.Instance);

        await job.ReconcileAsync(CancellationToken.None);

        Assert.Equal(At.AddDays(-1), engagement.Cutoff);
        Assert.Equal(100, engagement.Limit);
        Assert.Equal(1, orders.ExistsCalls);
        Assert.Equal(releases, engagement.ReleaseCalls);
    }

    [Fact]
    public async Task Full_page_does_not_starve_later_orphaned_reservations()
    {
        var engagement = new FakeEngagementApi { FullFirstPage = true };
        var orders = new FakeOrders(true);
        var job = new ReconcileDiscountReservationsJob(engagement, orders,
            new FixedClock(), NullLogger<ReconcileDiscountReservationsJob>.Instance);

        await job.ReconcileAsync(CancellationToken.None);

        Assert.Equal(2, engagement.PageCalls);
        Assert.Equal(101, orders.ExistsCalls);
    }

    private sealed class FixedClock : IDateTimeProvider
    {
        public DateTime UtcNow => At;
        public DateTime Now => UtcNow;
    }

    private sealed class FakeEngagementApi : IEngagementPricingApi, IEngagementReservationApi
    {
        public DateTime Cutoff { get; private set; }
        public int Limit { get; private set; }
        public int ReleaseCalls { get; private set; }
        public int PageCalls { get; private set; }
        public bool FullFirstPage { get; init; }

        public Task<IReadOnlyList<EngagementStaleReservation>> ListStaleReservationsAsync(
            DateTime olderThanUtc, int limit, DateTime? afterExpiresAtUtc = null,
            Guid? afterReservationId = null, CancellationToken cancellationToken = default)
        {
            Cutoff = olderThanUtc;
            Limit = limit;
            PageCalls++;
            if (FullFirstPage && PageCalls == 1)
            {
                return Task.FromResult<IReadOnlyList<EngagementStaleReservation>>(
                    [.. Enumerable.Range(0, 100).Select(index =>
                        new EngagementStaleReservation(Guid.NewGuid(), OrderId,
                            At.AddDays(-3).AddMinutes(index)))]);
            }
            return Task.FromResult<IReadOnlyList<EngagementStaleReservation>>(
                [new(ReservationId, OrderId, At.AddDays(-2))]);
        }

        public Task<EngagementReservationCommitResult> ReleaseReservationAsync(
            Guid reservationId, Guid orderId, CancellationToken cancellationToken = default)
        {
            Assert.Equal(ReservationId, reservationId);
            Assert.Equal(OrderId, orderId);
            ReleaseCalls++;
            return Task.FromResult(new EngagementReservationCommitResult(true, false, null));
        }

        public Task<EngagementReservationCommitResult> CommitReservationAsync(
            Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> IsReservationCommittedAsync(
            Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementReservationRecoveryStatus> GetReservationRecoveryStatusAsync(
            Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<EngagementPricePreviewResult>> PreviewProductPricesAsync(
            IReadOnlyList<EngagementPricePreviewItem> items,
            Guid? customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            Guid? vendorId = null,
            CancellationToken cancellationToken = default) =>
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

    private sealed class FakeOrders(bool exists) : IOrderCommandRepository
    {
        public int ExistsCalls { get; private set; }

        public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default)
        {
            Assert.Equal(OrderId, id);
            ExistsCalls++;
            return Task.FromResult(exists);
        }

        public Task<Order?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Order?> GetOwnedAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Order>> ListOwnedAsync(Guid userId, Guid? customerId,
            Guid? storeId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public void Add(Order order) => throw new NotSupportedException();

        public void InsertVolumeGiftDecision(OrderVolumeGiftDecision decision) => throw new NotSupportedException();

        public void Delete(Order order) => throw new NotSupportedException();
        public Task<bool> ExistsAsync(System.Linq.Expressions.Expression<Func<Order, bool>> predicate, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> OrderLineExistsAsync(Guid orderLineId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> MatchesOrderPriceAsync(Guid orderLineId, Guid productId, long unitPriceMinorUnits, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<Guid?> FindDiscountReservationAsync(Guid orderId, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
