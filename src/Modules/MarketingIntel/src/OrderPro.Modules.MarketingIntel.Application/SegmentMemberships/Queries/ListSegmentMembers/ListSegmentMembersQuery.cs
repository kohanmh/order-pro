using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries.ListSegmentMembers;

public sealed record ListSegmentMembersQuery(Guid SegmentId) : IQuery<IReadOnlyList<Guid>>;
