using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Queries.GetFeatureSnapshots;

public sealed record GetFeatureSnapshotsQuery : IQuery<IReadOnlyList<FeatureSnapshotItemResponse>>;
