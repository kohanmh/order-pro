namespace OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Queries.GetFeatureSnapshots;

public sealed record FeatureSnapshotItemResponse(
    Guid Id,
    Guid UserId,
    FeatureSnapshotNamedRef? Customer,
    string Version,
    DateTime SnapshotAtUtc);
