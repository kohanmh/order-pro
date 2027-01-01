using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.SalesAi.Infrastructure.Database;

namespace OrderPro.Modules.SalesAi.Infrastructure.Decisions.Commands;

internal sealed class SalesDecisionCommandRepository(CommandRepositoryContext<SalesAiDbContext> context) : GenericCommandRepository<SalesDecision, Guid, SalesAiDbContext>(context), ISalesDecisionCommandRepository
{
}
