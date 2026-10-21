using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Operational.Queries.ListSegmentMemberships;

public sealed record ListOperationalSegmentMembershipsQuery : IQuery<IReadOnlyList<OperationalRecord>>;
