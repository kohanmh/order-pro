using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Commands.DeleteJourneyRun;

public sealed record DeleteJourneyRunCommand(Guid Id) : ICommand;
