using OrderPro.BuildingBlocks.Application.Data;
namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;

internal sealed record VisitorScopeRow(Guid Id, bool IsActive, Guid? SalesLineId, Guid? VendorBranchId);

internal partial interface IVisitorQueryRepository : IQueryRepository
{
    Task<VisitorScopeRow?> FindSubjectAsync(Guid subjectId, bool activeOnly, CancellationToken cancellationToken);
}
