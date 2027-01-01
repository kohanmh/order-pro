using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.Modules.SalesAi.Application.Roi.Queries.GetSalesRoi;

public interface IGetSalesRoiQueryRepository : IQueryRepository
{
    Task<SalesRoi> ReadAsync(GetSalesRoiQuery request, CancellationToken cancellationToken);
}
