using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Journeys.Commands.DeleteJourney;

public sealed record DeleteJourneyCommand(Guid Id) : ICommand;
