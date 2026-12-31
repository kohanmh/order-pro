namespace OrderPro.Modules.Engagement.Domain.PushCampaigns;

public interface IPushCampaignCommandRepository : IGenericCommandRepository<PushCampaign, Guid>
{

    void SetOriginalRowVersion(PushCampaign campaign, byte[] rowVersion);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);
}
