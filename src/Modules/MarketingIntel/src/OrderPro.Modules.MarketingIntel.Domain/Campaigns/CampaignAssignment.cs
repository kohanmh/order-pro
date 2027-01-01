using OrderPro.BuildingBlocks.Domain;

using OrderPro.Modules.MarketingIntel.Domain.CustomerEvents;

namespace OrderPro.Modules.MarketingIntel.Domain.Campaigns;

public sealed class CampaignAssignment : Entity<Guid>
{
    private CampaignAssignment()
    {
    }

    private CampaignAssignment(Guid id) : base(id)
    {
    }

    public Guid CampaignId { get; private set; }
    public Guid UserId { get; private set; }
    public Guid? CustomerId { get; private set; }
    public AssignmentVariant Variant { get; private set; }
    public ContentVariant Content { get; private set; }
    public string AssignmentKey { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }

    public static CampaignAssignment Create(
        Guid campaignId,
        Guid userId,
        AssignmentVariant variant,
        ContentVariant content,
        DateTime now,
        Guid? customerId = null) =>
        new CampaignAssignment(Guid.NewGuid())
        {
            CampaignId = campaignId,
            UserId = userId,
            CustomerId = CustomerEvent.EmptyToNull(customerId),
            Variant = variant,
            Content = content,
            AssignmentKey = Guid.NewGuid().ToString("N"),
            CreatedAtUtc = now
        };
}
