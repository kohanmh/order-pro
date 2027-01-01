using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.MarketingIntel.Domain.Journeys;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Journeys.JourneyRuns.Commands;

internal sealed class JourneyRunCommandRepository(CommandRepositoryContext<MarketingIntelDbContext> context)
    : GenericCommandRepository<JourneyRun, Guid, MarketingIntelDbContext>(context), IJourneyRunCommandRepository;
