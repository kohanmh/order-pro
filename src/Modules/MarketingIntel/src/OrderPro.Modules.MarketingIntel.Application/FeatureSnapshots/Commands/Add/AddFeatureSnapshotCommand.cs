using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Commands.Add;

public sealed record AddFeatureSnapshotCommand(
    Guid CustomerId,
    string? Version,
    string? ValuesJson) : ICommand<Guid>;
