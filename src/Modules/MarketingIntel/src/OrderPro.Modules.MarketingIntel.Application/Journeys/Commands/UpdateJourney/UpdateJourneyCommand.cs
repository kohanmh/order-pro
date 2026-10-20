using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Journeys.Commands.UpdateJourney;

public sealed record UpdateJourneyCommand(Guid Id, string Name, string? DefinitionJson, bool IsActive) : ICommand;
