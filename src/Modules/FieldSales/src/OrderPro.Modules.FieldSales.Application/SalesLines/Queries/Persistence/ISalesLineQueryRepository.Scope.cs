using OrderPro.BuildingBlocks.Application.Data;
namespace OrderPro.Modules.FieldSales.Application.SalesLines.Queries.Persistence;

internal sealed record SalesLineScopeRow(bool IsActive, Guid? VendorBranchId);

internal partial interface ISalesLineQueryRepository : IQueryRepository
{
    Task<SalesLineScopeRow?> FindLineAsync(Guid id, CancellationToken cancellationToken);
}
