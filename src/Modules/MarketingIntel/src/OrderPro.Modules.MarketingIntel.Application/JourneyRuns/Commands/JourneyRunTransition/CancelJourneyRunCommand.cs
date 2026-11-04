using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Commands.JourneyRunTransition;

public sealed record CancelJourneyRunCommand(Guid Id) : ICommand;
