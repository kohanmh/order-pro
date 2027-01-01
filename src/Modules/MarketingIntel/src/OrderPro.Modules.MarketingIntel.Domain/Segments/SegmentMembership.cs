using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain.CustomerEvents;

namespace OrderPro.Modules.MarketingIntel.Domain.Segments;

public sealed class SegmentMembership : Entity<Guid>
{
    private SegmentMembership()
    {
    }

    private SegmentMembership(Guid id) : base(id)
    {
    }

    public Guid SegmentId { get; private set; }
    public Guid UserId { get; private set; }
    public Guid? CustomerId { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public DateTime AddedAtUtc { get; private set; }
    public DateTime? ValidToUtc { get; private set; }

    public static Result<SegmentMembership> Add(
        Guid segmentId,
        Guid userId,
        DateTime now,
        Guid? customerId = null,
        string? reason = null,
        DateTime? validFromUtc = null,
        DateTime? validToUtc = null)
    {
        if (segmentId == Guid.Empty || userId == Guid.Empty)
        {
            return Result.Failure<SegmentMembership>(MarketingIntelErrors.Invalid);
        }

        return new SegmentMembership(Guid.NewGuid())
        {
            SegmentId = segmentId,
            UserId = userId,
            CustomerId = CustomerEvent.EmptyToNull(customerId),
            Reason = CustomerEvent.Trim(reason, 255),
            AddedAtUtc = validFromUtc ?? now,
            ValidToUtc = validToUtc
        };
    }

    public Result Update(
        Guid segmentId,
        Guid userId,
        Guid? customerId,
        string? reason,
        DateTime? validFromUtc,
        DateTime? validToUtc)
    {
        if (segmentId == Guid.Empty || userId == Guid.Empty)
        {
            return Result.Failure(MarketingIntelErrors.Invalid);
        }

        SegmentId = segmentId;
        UserId = userId;
        CustomerId = CustomerEvent.EmptyToNull(customerId);
        Reason = CustomerEvent.Trim(reason, 255);
        if (validFromUtc is DateTime from)
        {
            AddedAtUtc = from;
        }

        ValidToUtc = validToUtc;
        return Result.Success();
    }
}
