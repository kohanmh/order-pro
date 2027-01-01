using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.MarketingIntel.Domain.Campaigns;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Campaigns.Deliveries.Commands;

internal sealed class ChannelDeliveryLogCommandRepository(CommandRepositoryContext<MarketingIntelDbContext> context)
    : GenericCommandRepository<ChannelDeliveryLog, Guid, MarketingIntelDbContext>(context), IChannelDeliveryLogCommandRepository
{
    public Task<ChannelDeliveryLog?> GetDeliveryByExternalIdAsync(string externalId, CancellationToken cancellationToken) =>
        FirstRelatedAsync<ChannelDeliveryLog>(item => item.ExternalId == externalId, cancellationToken);

    public Task<int> CountDeliveriesAsync(Guid userId, IntelChannel channel, DateTime sinceUtc, CancellationToken cancellationToken) =>
        CountAsync(item => item.UserId == userId && item.Channel == channel && item.CreatedAtUtc >= sinceUtc, cancellationToken);
}
