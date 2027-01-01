using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain.Webhooks;

public interface IOutboundWebhookCommandRepository : IGenericCommandRepository<OutboundWebhook, Guid>
{
    Task<IReadOnlyList<OutboundWebhook>> ListActiveWebhooksAsync(CancellationToken cancellationToken);
}
