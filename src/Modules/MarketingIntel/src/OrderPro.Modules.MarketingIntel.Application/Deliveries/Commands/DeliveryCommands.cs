using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Deliveries.Commands;

public sealed record ApplyDeliveryCallbackCommand(
    string ExternalId,
    DeliveryStatus Status,
    string? Provider,
    string? ErrorCode) : ICommand;
