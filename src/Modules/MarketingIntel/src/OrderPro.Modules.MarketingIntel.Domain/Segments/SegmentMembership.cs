using OrderPro.Modules.MarketingIntel.Domain.CustomerEvents;

namespace OrderPro.Modules.MarketingIntel.Domain.Segments;

public sealed class SegmentMembership
{
    private SegmentMembership()
    {
    }

    public Guid Id { get; private set; }
    public Guid SegmentId { get; private set; }
    public Guid UserId { get; private set; }
    public Guid? CustomerId { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public DateTime AddedAtUtc { get; private set; }
    public DateTime? ValidToUtc { get; private set; }

    public static SegmentMembership Add(Guid segmentId, Guid userId, DateTime now, Guid? customerId = null, string? reason = null) =>
        new()
        {
            Id = Guid.NewGuid(),
            SegmentId = segmentId,
            UserId = userId,
            CustomerId = CustomerEvent.EmptyToNull(customerId),
            Reason = CustomerEvent.Trim(reason, 255),
            AddedAtUtc = now
        };
}
