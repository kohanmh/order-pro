namespace OrderPro.Modules.Engagement.Domain.PushCampaigns.CampaignMutationReceipts;

public interface ICampaignMutationReceiptRepository
{
    Task<CampaignMutationReceipt?> GetByKeyAsync(string key, CancellationToken cancellationToken = default);

    void Insert(CampaignMutationReceipt receipt);

    void DeleteByResourceId(Guid resourceId);
}
