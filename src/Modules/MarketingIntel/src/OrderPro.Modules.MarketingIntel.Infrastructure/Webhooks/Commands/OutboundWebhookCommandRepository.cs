using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.MarketingIntel.Domain.Webhooks;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Webhooks.Commands;

internal sealed class OutboundWebhookCommandRepository(CommandRepositoryContext<MarketingIntelDbContext> context)
    : GenericCommandRepository<OutboundWebhook, Guid, MarketingIntelDbContext>(context), IOutboundWebhookCommandRepository
{
    public async Task<IReadOnlyList<OutboundWebhook>> ListActiveWebhooksAsync(CancellationToken cancellationToken) =>
        await LoadAsync(item => item.IsActive, cancellationToken);
}
