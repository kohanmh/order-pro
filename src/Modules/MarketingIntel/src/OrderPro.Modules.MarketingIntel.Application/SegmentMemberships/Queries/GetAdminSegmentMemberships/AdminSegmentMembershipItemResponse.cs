namespace OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries.GetAdminSegmentMemberships;

public sealed record AdminSegmentMembershipItemResponse(
    Guid Id,
    Guid SegmentId,
    Guid UserId,
    Guid? CustomerId,
    string Reason,
    DateTime AddedAtUtc,
    DateTime ValidFromUtc,
    DateTime? ValidToUtc);
