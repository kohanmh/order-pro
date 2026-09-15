namespace OrderPro.Modules.Engagement.Domain.Campaigns;

public interface ICampaignMutationReceiptRepository
{
    Task<CampaignMutationReceipt?> GetByKeyAsync(string key, CancellationToken cancellationToken = default);

    void Insert(CampaignMutationReceipt receipt);

    void DeleteByResourceId(Guid resourceId);
}
