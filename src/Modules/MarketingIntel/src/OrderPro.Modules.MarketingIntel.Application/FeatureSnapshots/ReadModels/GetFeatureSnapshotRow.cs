namespace OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.ReadModels;

public sealed record GetFeatureSnapshotRow(
    Guid Id,
    Guid UserId,
    Guid? CustomerId,
    string Version,
    string ValuesJson,
    DateTime SnapshotAtUtc);
