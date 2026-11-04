namespace OrderPro.Modules.MarketingIntel.Application.Webhooks.Queries.ListWebhooks;

public sealed record ListedWebhook(Guid Id, string Name, string Destination, bool IsActive);
