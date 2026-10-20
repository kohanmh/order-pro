using OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Queries.GetFeatureSnapshots;

namespace OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Queries.GetFeatureSnapshot;

public sealed record FeatureSnapshotResponse(
    Guid Id,
    Guid UserId,
    FeatureSnapshotNamedRef? Customer,
    string Version,
    string ValuesJson,
    DateTime SnapshotAtUtc);
