using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;

namespace OrderPro.Modules.Ordering.Infrastructure.Admin.Queries;

internal sealed partial class AdminQueryRepository(IDapperQueryExecutor<OrderingQueryModule> executor) : IAdminQueryRepository
{
    public Task<IReadOnlyList<AdminAssignmentResponse>> GetAssignmentsAsync(Guid? driverId, string? search, string[] matchedStatuses, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (250)
                a.Id,
                a.OrderId,
                a.DriverId,
                a.Status,
                a.AssignedAtUtc,
                a.ProofObjectKey,
                a.ProofContentType,
                a.RecipientName,
                a.FailureReason
            FROM [ordering].DeliveryAssignments AS a
            WHERE (@DriverId IS NULL OR a.DriverId = @DriverId)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), a.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), a.OrderId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), a.DriverId) LIKE N'%' + @Search + N'%'
                    OR ISNULL(a.Status, N'') LIKE N'%' + @Search + N'%'
                    OR ISNULL(a.RecipientName, N'') LIKE N'%' + @Search + N'%'
                    OR ISNULL(a.FailureReason, N'') LIKE N'%' + @Search + N'%'
                    OR (@HasStatusMatch = 1 AND a.Status IN @Statuses)
                  )
            ORDER BY a.AssignedAtUtc DESC, a.Id DESC;
            """;
        bool hasStatusMatch = matchedStatuses.Length > 0;
        return executor.QueryAsync<AdminAssignmentResponse>(QueryConsistency.Eventual, "ordering.admin.assignments", sql,
            new { DriverId = driverId, Search = search, HasStatusMatch = hasStatusMatch ? 1 : 0, Statuses = hasStatusMatch ? matchedStatuses : [string.Empty] }, cancellationToken);
    }
}
