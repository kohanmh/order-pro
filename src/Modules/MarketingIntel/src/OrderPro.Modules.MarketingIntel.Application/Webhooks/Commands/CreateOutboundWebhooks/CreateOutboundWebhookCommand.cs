using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Webhooks.Commands.CreateOutboundWebhooks;

public sealed record CreateOutboundWebhookCommand(string Name, string Destination, string Secret, string? EventsJson) : ICommand<Guid>;
