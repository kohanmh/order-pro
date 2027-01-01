using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.SalesAi.Infrastructure.Database;

namespace OrderPro.Modules.SalesAi.Infrastructure.Briefings.Commands;

internal sealed class DailySalesBriefingCommandRepository(CommandRepositoryContext<SalesAiDbContext> context) : GenericCommandRepository<DailySalesBriefing, Guid, SalesAiDbContext>(context), IDailySalesBriefingCommandRepository
{
    public Task<DailySalesBriefing?> GetForVisitorAsync(Guid visitorUserId, DateOnly briefingDate, CancellationToken cancellationToken) => FirstRelatedAsync<DailySalesBriefing>(item => item.VisitorUserId == visitorUserId && item.BriefingDate == briefingDate, cancellationToken, tracked: true);
}
