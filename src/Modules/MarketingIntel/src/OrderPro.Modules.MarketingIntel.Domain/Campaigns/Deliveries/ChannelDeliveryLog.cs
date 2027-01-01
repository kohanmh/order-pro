using OrderPro.BuildingBlocks.Domain;

using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.Modules.MarketingIntel.Domain.CustomerEvents;

namespace OrderPro.Modules.MarketingIntel.Domain.Campaigns;

public sealed class ChannelDeliveryLog : AggregateRoot<Guid>
{
    private ChannelDeliveryLog()
    {
    }

    private ChannelDeliveryLog(Guid id) : base(id)
    {
    }

    public Guid? UserId { get; private set; }
    public IntelChannel Channel { get; private set; }
    public DeliveryStatus Status { get; private set; }
    public string Provider { get; private set; } = string.Empty;
    public string ExternalId { get; private set; } = string.Empty;
    public Guid? CampaignId { get; private set; }
    public Guid? ExecutionId { get; private set; }
    public string ErrorCode { get; private set; } = string.Empty;
    public string PayloadJson { get; private set; } = "{}";
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public static ChannelDeliveryLog Queue(
        Guid? userId,
        IntelChannel channel,
        Guid? campaignId,
        Guid? executionId,
        DateTime now) =>
        new ChannelDeliveryLog(Guid.NewGuid())
        {
            UserId = CustomerEvent.EmptyToNull(userId),
            Channel = channel,
            Status = DeliveryStatus.Queued,
            CampaignId = CustomerEvent.EmptyToNull(campaignId),
            ExecutionId = CustomerEvent.EmptyToNull(executionId),
            PayloadJson = "{}",
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

    public void ApplyCallback(DeliveryStatus status, string? provider, string? externalId, string? errorCode, DateTime now)
    {
        Status = status;
        if (!string.IsNullOrWhiteSpace(provider))
        {
            Provider = CustomerEvent.Trim(provider, 64);
        }

        if (!string.IsNullOrWhiteSpace(externalId))
        {
            ExternalId = CustomerEvent.Trim(externalId, 128);
        }

        ErrorCode = CustomerEvent.Trim(errorCode, 64);
        UpdatedAtUtc = now;
    }
}
