using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.MarketingIntel.Domain.Campaigns;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Campaigns.Commands;

internal sealed class IntelCampaignCommandRepository(CommandRepositoryContext<MarketingIntelDbContext> context)
    : GenericCommandRepository<IntelCampaign, Guid, MarketingIntelDbContext>(context), IIntelCampaignCommandRepository
{
    public async Task<IReadOnlyList<IntelCampaign>> ListCampaignsAsync(CancellationToken cancellationToken) =>
        await LoadDescendingWithAsync(_ => true, item => item.UpdatedAtUtc, cancellationToken);
}
