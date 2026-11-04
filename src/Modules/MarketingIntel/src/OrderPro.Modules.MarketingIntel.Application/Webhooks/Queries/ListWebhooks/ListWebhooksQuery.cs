using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Webhooks.Queries.ListWebhooks;
public sealed record ListWebhooksQuery : IQuery<IReadOnlyList<ListedWebhook>>;
