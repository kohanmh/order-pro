using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries.GetSegmentMembership;

public sealed record GetSegmentMembershipQuery(Guid Id) : IQuery<SegmentMembershipResponse>;
