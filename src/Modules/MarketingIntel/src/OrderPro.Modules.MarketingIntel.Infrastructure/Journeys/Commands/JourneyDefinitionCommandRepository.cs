using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.MarketingIntel.Domain.Journeys;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Journeys.Commands;

internal sealed class JourneyDefinitionCommandRepository(CommandRepositoryContext<MarketingIntelDbContext> context)
    : GenericCommandRepository<JourneyDefinition, Guid, MarketingIntelDbContext>(context), IJourneyDefinitionCommandRepository;
