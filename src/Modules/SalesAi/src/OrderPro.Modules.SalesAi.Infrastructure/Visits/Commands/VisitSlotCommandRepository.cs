using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.SalesAi.Infrastructure.Database;

namespace OrderPro.Modules.SalesAi.Infrastructure.Visits.Commands;

internal sealed class VisitSlotCommandRepository(CommandRepositoryContext<SalesAiDbContext> context) : GenericCommandRepository<VisitSlot, Guid, SalesAiDbContext>(context), IVisitSlotCommandRepository
{
}
