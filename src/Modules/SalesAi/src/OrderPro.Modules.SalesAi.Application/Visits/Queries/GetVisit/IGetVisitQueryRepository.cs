using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.SalesAi.Application.Visits.Queries.GetVisit;

public interface IGetVisitQueryRepository : IQueryRepository
{
    Task<GetVisitRow?> ReadAsync(GetVisitQuery request, CancellationToken cancellationToken);
}
