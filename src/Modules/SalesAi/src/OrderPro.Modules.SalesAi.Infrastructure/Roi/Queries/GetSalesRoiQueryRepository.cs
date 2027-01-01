using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.SalesAi.Infrastructure.Database.Queries;
using OrderPro.Modules.SalesAi.Application.Roi.Queries.GetSalesRoi;

namespace OrderPro.Modules.SalesAi.Infrastructure.Roi.Queries;

internal sealed class GetSalesRoiQueryRepository(IDapperQueryExecutor<SalesAiQueryModule> executor) : IGetSalesRoiQueryRepository
{
    public async Task<SalesRoi> ReadAsync(GetSalesRoiQuery request, CancellationToken cancellationToken)
    {
        int accepted = await executor.ExecuteScalarAsync<int>(QueryConsistency.Eventual, "SalesAi.GetSalesRoi.Count", "SELECT COUNT(*) FROM [salesai].Offers WHERE Status = @Status;", new { Status = "Accepted" }, cancellationToken);
        decimal amount = await executor.ExecuteScalarAsync<decimal>(QueryConsistency.Eventual, "SalesAi.GetSalesRoi.Amount", "SELECT COALESCE(SUM(Amount), 0) FROM [salesai].Offers WHERE Status = @Status;", new { Status = "Accepted" }, cancellationToken);
        return new SalesRoi(accepted, amount);
    }
}
