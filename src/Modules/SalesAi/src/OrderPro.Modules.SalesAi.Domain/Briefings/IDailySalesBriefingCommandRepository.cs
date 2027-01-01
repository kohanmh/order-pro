using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.SalesAi.Domain.Briefings;

public interface IDailySalesBriefingCommandRepository : IGenericCommandRepository<DailySalesBriefing, Guid>
{
    Task<DailySalesBriefing?> GetForVisitorAsync(Guid visitorUserId, DateOnly briefingDate, CancellationToken cancellationToken);
}
