using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.FieldSales.Application.SalesLines.Queries.Persistence;
namespace OrderPro.Modules.FieldSales.Infrastructure.SalesLines.Queries;

internal sealed partial class SalesLineQueryRepository
{
    public Task<SalesLineScopeRow?> FindLineAsync(Guid id, CancellationToken cancellationToken) =>
        executor.QuerySingleOrDefaultAsync<SalesLineScopeRow>(
            QueryConsistency.Strong, "fieldsales.sales-line.find-scope",
            "SELECT IsActive, VendorBranchId FROM [fieldsales].SalesLines WHERE Id = @Id;",
            new { Id = id }, cancellationToken);
}
