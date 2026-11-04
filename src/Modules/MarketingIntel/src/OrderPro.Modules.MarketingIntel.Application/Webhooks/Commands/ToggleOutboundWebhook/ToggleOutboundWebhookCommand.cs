using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Webhooks.Commands.ToggleOutboundWebhook;

public sealed record ToggleOutboundWebhookCommand(Guid Id) : ICommand;
