namespace OrderPro.Modules.SalesAi.Application.Roi.Queries.GetSalesRoi;

public interface IGetSalesRoiQueryRepository
{
    Task<SalesRoi> ReadAsync(GetSalesRoiQuery request, CancellationToken cancellationToken);
}
