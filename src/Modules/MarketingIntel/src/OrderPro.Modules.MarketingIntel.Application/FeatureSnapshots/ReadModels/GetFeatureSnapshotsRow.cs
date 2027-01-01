namespace OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.ReadModels;

public sealed record GetFeatureSnapshotsRow(
    Guid Id,
    Guid UserId,
    Guid? CustomerId,
    string Version,
    DateTime SnapshotAtUtc);
