using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Orders.Events;
using OrderPro.Modules.Ordering.Domain.PaymentMethods;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Exceptions;
using OrderPro.Modules.Ordering.IntegrationEvents;
using OrderPro.Modules.Engagement.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.CheckoutCart;

internal sealed class OrderSubmittedDomainEventHandler(
    IOrderCommandRepository orders,
    IPaymentMethodCommandRepository payments,
    IEngagementReservationApi engagement,
    ITransactionalEventPublisher<OrderingWriteModule> bus,
    ILogger<OrderSubmittedDomainEventHandler> logger) : DomainEventHandler<OrderSubmittedDomainEvent>
{
    public override async Task Handle(
        OrderSubmittedDomainEvent domainEvent,
        CancellationToken cancellationToken = default)
    {
        Order? order = await orders.GetByIdAsync(domainEvent.OrderId, cancellationToken);
        if (order is null)
        {
            throw new OrderProException(nameof(OrderSubmittedDomainEvent), OrderErrors.NotFound(domainEvent.OrderId));
        }

        if (order.DiscountReservationId is Guid reservationId)
        {
            EngagementReservationCommitResult commit = await engagement.CommitReservationAsync(
                reservationId,
                order.Id,
            cancellationToken);
            if (!commit.Succeeded)
            {
                throw new DiscountCommitException(commit.ErrorCode ?? "unknown", commit.IsTerminal);
            }
        }

        logger.LogInformation("OrderSubmittedDomainEventHandler - sending integration event...");

        Guid? paymentMethodId = order.VendorOrders.Select(x => x.PaymentMethodId).FirstOrDefault();
        PaymentMethod? payment = paymentMethodId is Guid methodId && methodId != Guid.Empty
            ? await payments.GetByIdAsync(methodId, cancellationToken)
            : null;

        await bus.PublishAsync(
            new OrderSubmittedIntegrationEvent(
                domainEvent.Id,
                domainEvent.OccurredOnUtc,
                order.Id,
                order.UserId,
                order.CustomerId,
                order.StoreId,
                order.CustomerNameSnapshot,
                order.StoreNameSnapshot,
                order.VendorNameSnapshot,
                order.CustomerNationalCodeSnapshot,
                order.CustomerEconomicCodeSnapshot,
                order.CustomerAddressSnapshot,
                order.CustomerPostalCodeSnapshot,
                order.StoreAddressSnapshot,
                order.SubtotalMinorUnits,
                order.DiscountMinorUnits,
                order.TaxMinorUnits,
                order.TotalMinorUnits,
                order.Currency,
                order.DiscountReservationId,
                [.. order.Lines.Select(line => new OrderSubmittedLine(
                    line.Id,
                    line.ProductId,
                    line.VendorBranchId,
                    line.Quantity,
                    line.UnitPriceMinorUnits,
                    line.UnitCostMinorUnits,
                    line.PricingSource,
                    line.PricingReference,
                    line.ProductNameSnapshot,
                    line.ProductSkuSnapshot,
                    line.UnitSnapshot,
                    line.VendorNameSnapshot,
                    line.DiscountMinorUnits,
                    line.TaxPercent,
                    line.TaxMinorUnits))],
                paymentMethodId,
                payment?.UsesCustomerCredit ?? false,
                payment?.UsesWallet ?? false,
                (byte)order.InventoryReservationMode),
            new EventDeliveryOptions { SeparateBroadcastDeliveryId = true },
            cancellationToken);
    }
}
