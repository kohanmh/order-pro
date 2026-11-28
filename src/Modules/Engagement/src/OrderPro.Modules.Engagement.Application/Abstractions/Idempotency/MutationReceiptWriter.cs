using OrderPro.Modules.Engagement.Domain.PushCampaigns.CampaignMutationReceipts;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

internal static class MutationReceiptWriter
{
    public static Result Insert(
        ICampaignMutationReceiptRepository receipts,
        string key,
        string fingerprint,
        Guid resourceId,
        string operation,
        DateTime now)
    {
        Result<CampaignMutationReceipt> receipt = CampaignMutationReceipt.Create(
            key.Trim(),
            fingerprint,
            resourceId,
            operation,
            now);
        if (receipt.IsFailure)
        {
            return Result.Failure(receipt.Error);
        }

        receipts.Insert(receipt.Value);
        return Result.Success();
    }
}
