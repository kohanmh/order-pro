using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Commands.Delete;

public sealed record DeleteFeatureSnapshotCommand(Guid Id) : ICommand;
