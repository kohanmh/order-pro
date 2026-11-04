using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Webhooks.Commands.SetWebhookActive;

public sealed record SetWebhookActiveCommand(Guid Id, bool IsActive) : ICommand;
