using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Experiments.Commands.Delete;

public sealed record DeleteExperimentCommand(Guid Id) : ICommand;
