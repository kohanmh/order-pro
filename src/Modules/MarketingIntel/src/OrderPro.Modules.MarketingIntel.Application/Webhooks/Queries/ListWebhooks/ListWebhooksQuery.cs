using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Webhooks.Queries.ListWebhooks;
public sealed record ListWebhooksQuery(string SearchTerm = "") : IQuery<IReadOnlyList<ListedWebhook>>;
