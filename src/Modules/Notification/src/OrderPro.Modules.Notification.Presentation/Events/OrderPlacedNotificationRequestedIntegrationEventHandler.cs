using MediatR;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Exceptions;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueuePush;
using OrderPro.Modules.Notification.Domain.Deliveries;
using OrderPro.Modules.Notification.IntegrationEvents;

namespace OrderPro.Modules.Notification.Presentation.Events;

internal sealed class OrderPlacedNotificationRequestedIntegrationEventHandler(ISender sender)
    : IntegrationEventHandler<OrderPlacedNotificationRequestedIntegrationEvent>
{
    public override async Task Handle(
        OrderPlacedNotificationRequestedIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default)
    {
        Result<int> result = await sender.Send(
            new EnqueuePushCommand(
                [integrationEvent.UserId],
                false,
                "سفارش ثبت شد",
                $"سفارش شما به مبلغ {integrationEvent.TotalMinorUnits} {integrationEvent.Currency} ثبت شد.",
                null,
                null,
                integrationEvent.OrderId.ToString("D"),
                $"place-order-notify:{integrationEvent.OrderId:D}",
                NotificationPurpose.Transactional,
                "ordering"),
            cancellationToken);

        if (result.IsFailure)
        {
            throw new OrderProException(nameof(EnqueuePushCommand), result.Error);
        }
    }
}
