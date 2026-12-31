using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Ordering.Application.Abstractions.DiscountRecovery;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Orders.Events;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Outbox;

internal sealed class DiscountCommitRecoveryStore(
    UnifiedMessagingRecovery<OrderingDbContext> recovery, IOrderCommandRepository orders)
    : IDiscountCommitRecoveryStore
{
    public async Task<DiscountCommitRecoveryMessage?> FindDeadLetterAsync(Guid outboxMessageId, CancellationToken cancellationToken)
    {
        OrderSubmittedDomainEvent? submitted = await recovery.FindDeadLetterDomainEventAsync<OrderSubmittedDomainEvent>(outboxMessageId, cancellationToken);
        if (submitted is null || !await orders.ExistsAsync(submitted.OrderId, cancellationToken))
        {
            return null;
        }
        return new DiscountCommitRecoveryMessage(submitted.OrderId,
            await orders.FindDiscountReservationAsync(submitted.OrderId, cancellationToken));
    }

    public Task<bool> TryRequeueAsync(Guid outboxMessageId, Guid orderId, Guid reservationId, CancellationToken cancellationToken) =>
        recovery.TryRequeueDomainEventAsync<OrderSubmittedDomainEvent>(outboxMessageId,
            async (submitted, ct) => submitted.OrderId == orderId
                && await orders.FindDiscountReservationAsync(orderId, ct) == reservationId, cancellationToken);
}
