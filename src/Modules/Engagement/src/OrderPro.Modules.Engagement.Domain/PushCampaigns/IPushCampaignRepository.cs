namespace OrderPro.Modules.Engagement.Domain.PushCampaigns;

public interface IPushCampaignRepository
{
    Task<PushCampaign?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    void Insert(PushCampaign campaign);

    void Delete(PushCampaign campaign);

    void SetOriginalRowVersion(PushCampaign campaign, byte[] rowVersion);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);
}
