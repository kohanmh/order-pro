using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Commands.Add;

public sealed record AddFeatureSnapshotCommand(
    Guid UserId,
    string? Version,
    string? ValuesJson,
    Guid? CustomerId = null) : ICommand<Guid>;
