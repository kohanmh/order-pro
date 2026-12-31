using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;
namespace OrderPro.Modules.FieldSales.Infrastructure.Visitors.Queries;

internal sealed partial class VisitorQueryRepository
{
    public Task<VisitorScopeRow?> FindSubjectAsync(Guid subjectId, bool activeOnly, CancellationToken cancellationToken) =>
        executor.QuerySingleOrDefaultAsync<VisitorScopeRow>(
            QueryConsistency.Strong, "fieldsales.visitor.find-subject",
            """
            SELECT TOP (1) Id, IsActive, SalesLineId, VendorBranchId
            FROM [fieldsales].VisitorProfiles
            WHERE (UserId = @SubjectId OR Id = @SubjectId) AND (@ActiveOnly = 0 OR IsActive = 1);
            """, new { SubjectId = subjectId, ActiveOnly = activeOnly }, cancellationToken);
}
