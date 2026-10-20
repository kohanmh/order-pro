using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Queries.GetFeatureSnapshot;

public sealed record GetFeatureSnapshotQuery(Guid Id) : IQuery<FeatureSnapshotResponse>;
