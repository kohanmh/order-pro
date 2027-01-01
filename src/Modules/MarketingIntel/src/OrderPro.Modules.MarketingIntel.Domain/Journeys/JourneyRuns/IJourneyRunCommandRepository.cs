using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain.Journeys;

public interface IJourneyRunCommandRepository : IGenericCommandRepository<JourneyRun, Guid>;
