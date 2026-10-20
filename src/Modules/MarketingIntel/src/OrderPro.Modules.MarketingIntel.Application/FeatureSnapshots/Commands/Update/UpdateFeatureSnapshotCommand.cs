using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Commands.Update;

public sealed record UpdateFeatureSnapshotCommand(
    Guid Id,
    string? Version,
    string? ValuesJson,
    Guid? CustomerId) : ICommand;
