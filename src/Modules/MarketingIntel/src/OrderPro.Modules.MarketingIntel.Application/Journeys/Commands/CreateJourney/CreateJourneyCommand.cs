using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Journeys.Commands.CreateJourney;

public sealed record CreateJourneyCommand(string Name, string? DefinitionJson) : ICommand<Guid>;
