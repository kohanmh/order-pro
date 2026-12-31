using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.SearchAdminOrders;

namespace OrderPro.Modules.Ordering.Infrastructure.Admin.Queries;

internal sealed partial class AdminQueryRepository
{
    public Task<IReadOnlyList<SearchAdminOrdersQueryHandler.OrderRow>> SearchAdminOrdersAsync(string? search, int? status, Guid? vendorBranchId, DateTime? createdAtUtc, Guid? id, int take, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                o.[Id],
                o.[CustomerNameSnapshot],
                o.[StoreNameSnapshot],
                o.[CreatedAtUtc]
            FROM [ordering].Orders AS o
            WHERE
                (
                    @Search IS NULL
                    OR LOWER(o.[CustomerNameSnapshot]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(o.[StoreNameSnapshot]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(o.[RecipientNameSnapshot]) LIKE N'%' + LOWER(@Search) + N'%'
                )
                AND (@Status IS NULL OR o.[Status] = @Status)
                AND (
                    @VendorBranchId IS NULL
                    OR EXISTS (
                        SELECT 1
                        FROM [ordering].VendorOrders AS v
                        WHERE v.OrderId = o.Id
                          AND v.VendorBranchId = @VendorBranchId
                    )
                )
                AND (
                    @CreatedAtUtc IS NULL
                    OR o.[CreatedAtUtc] < @CreatedAtUtc
                    OR (
                        o.[CreatedAtUtc] = @CreatedAtUtc
                        AND o.[Id] < @Id
                    )
                )
            ORDER BY
                o.[CreatedAtUtc] DESC,
                o.[Id] DESC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;
        return executor.QueryAsync<SearchAdminOrdersQueryHandler.OrderRow>(QueryConsistency.Strong, "ordering.admin.searchadminorders", sql, new { Search = search, Status = status, VendorBranchId = vendorBranchId, CreatedAtUtc = createdAtUtc, Id = id, Take = take }, cancellationToken);
    }
}
