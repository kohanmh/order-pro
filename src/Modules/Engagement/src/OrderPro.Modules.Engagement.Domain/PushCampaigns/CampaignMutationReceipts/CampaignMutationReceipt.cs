
using OrderPro.Modules.Engagement.Domain.PushCampaigns;
namespace OrderPro.Modules.Engagement.Domain.PushCampaigns.CampaignMutationReceipts;

public sealed class CampaignMutationReceipt
{
    private CampaignMutationReceipt()
    {
    }

    public Guid Id { get; private set; }
    public string IdempotencyKey { get; private set; } = null!;
    public string RequestFingerprint { get; private set; } = null!;
    public Guid ResourceId { get; private set; }
    public string Operation { get; private set; } = null!;
    public DateTime CreatedAtUtc { get; private set; }

    public static Result<CampaignMutationReceipt> Create(
        string key,
        string fingerprint,
        Guid resourceId,
        string operation,
        DateTime now)
    {
        if (resourceId == Guid.Empty
            || string.IsNullOrWhiteSpace(key)
            || key.Trim().Length > 160
            || fingerprint.Length != 64)
        {
            return Result.Failure<CampaignMutationReceipt>(CampaignErrors.InvalidReceipt);
        }

        return new CampaignMutationReceipt
        {
            Id = Guid.NewGuid(),
            IdempotencyKey = key.Trim(),
            RequestFingerprint = fingerprint,
            ResourceId = resourceId,
            Operation = operation,
            CreatedAtUtc = now
        };
    }
}
