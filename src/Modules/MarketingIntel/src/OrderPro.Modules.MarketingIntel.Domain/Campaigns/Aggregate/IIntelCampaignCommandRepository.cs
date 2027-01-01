using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain.Campaigns;

public interface IIntelCampaignCommandRepository : IGenericCommandRepository<IntelCampaign, Guid>
{
    Task<IReadOnlyList<IntelCampaign>> ListCampaignsAsync(CancellationToken cancellationToken);
}
