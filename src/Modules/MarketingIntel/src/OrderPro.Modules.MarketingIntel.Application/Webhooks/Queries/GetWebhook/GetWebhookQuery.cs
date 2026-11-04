using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.MarketingIntel.Application.Webhooks.Queries.ListWebhooks;

namespace OrderPro.Modules.MarketingIntel.Application.Webhooks.Queries.GetWebhook;

public sealed record GetWebhookQuery(Guid Id) : IQuery<ListedWebhook>;
