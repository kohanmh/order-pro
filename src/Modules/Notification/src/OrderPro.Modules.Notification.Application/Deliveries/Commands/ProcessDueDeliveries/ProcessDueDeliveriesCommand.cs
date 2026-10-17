using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Notification.Application.Deliveries.Commands.ProcessDueDeliveries;

public sealed record ProcessDueDeliveriesCommand(int BatchSize) : ICommand<int>;
