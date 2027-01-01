using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain.Journeys;

public interface IJourneyDefinitionCommandRepository : IGenericCommandRepository<JourneyDefinition, Guid>;
