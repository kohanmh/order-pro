using MediatR;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Exceptions;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueueSms;
using OrderPro.Modules.Notification.Domain.Deliveries;
using OrderPro.Modules.Notification.IntegrationEvents;

namespace OrderPro.Modules.Notification.Presentation.Events;

[IntegrationEventRoute(typeof(OrderPlacedNotificationRequestedIntegrationEvent), "ordering", "notification.order-placed", "order-placed-notification-requested-integration-event", 1)]
internal sealed class OrderPlacedNotificationRequestedIntegrationEventHandler(ISender sender)
    : IntegrationEventHandler<OrderPlacedNotificationRequestedIntegrationEvent>
{
    public override async Task Handle(
        OrderPlacedNotificationRequestedIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default)
    {
        Result<int> result = await sender.Send(
            new EnqueueSmsCommand(
                [integrationEvent.UserId],
                null,
                $"سفارش شما به مبلغ {integrationEvent.TotalMinorUnits} {integrationEvent.Currency} ثبت شد.",
                integrationEvent.OrderId.ToString("D"),
                $"place-order-notify:{integrationEvent.OrderId:D}",
                NotificationPurpose.Transactional,
                "ordering"),
            cancellationToken);

        if (result.IsFailure)
        {
            throw new OrderProException(nameof(EnqueueSmsCommand), result.Error);
        }
    }
}
