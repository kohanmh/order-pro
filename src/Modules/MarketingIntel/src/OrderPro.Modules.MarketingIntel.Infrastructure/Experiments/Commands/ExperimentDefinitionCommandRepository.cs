using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.MarketingIntel.Domain.Experiments;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Experiments.Commands;

internal sealed class ExperimentDefinitionCommandRepository(CommandRepositoryContext<MarketingIntelDbContext> context)
    : GenericCommandRepository<ExperimentDefinition, Guid, MarketingIntelDbContext>(context), IExperimentDefinitionCommandRepository;
