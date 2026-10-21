namespace OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries.GetSegmentMembership;

public sealed record SegmentMembershipResponse(
    Guid Id,
    Guid SegmentId,
    Guid UserId,
    Guid? CustomerId,
    string Reason,
    DateTime AddedAtUtc,
    DateTime ValidFromUtc,
    DateTime? ValidToUtc);
