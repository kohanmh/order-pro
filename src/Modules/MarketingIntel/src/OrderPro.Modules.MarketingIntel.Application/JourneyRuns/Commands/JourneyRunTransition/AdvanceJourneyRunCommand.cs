using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Commands.JourneyRunTransition;

public sealed record AdvanceJourneyRunCommand(Guid Id, string? Step) : ICommand;
