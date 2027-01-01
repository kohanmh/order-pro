using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.MarketingIntel.Application.Operational.Queries;
using OrderPro.Modules.MarketingIntel.Application.Webhooks.Queries.ListWebhooks;

namespace OrderPro.Modules.MarketingIntel.Application.Webhooks.Queries;

public interface IWebhooksQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<ListedWebhook>> ListWebhooksAsync(string? search, CancellationToken cancellationToken);

    Task<ListedWebhook?> GetWebhookAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<OperationalRecord>> ListOperationalWebhooksAsync(CancellationToken cancellationToken);
}
