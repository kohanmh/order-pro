using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminCarts;
using CartListRow = OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminCarts.GetAdminCartsQueryHandler.CartListRow;

namespace OrderPro.Modules.Ordering.Infrastructure.Admin.Queries;

internal sealed partial class AdminQueryRepository
{
    public async Task<(int totalCount, IReadOnlyList<GetAdminCartsQueryHandler.CartListRow> rows)> GetAdminCartsAsync(Guid? customerId, bool occupiedOnly, bool emptyOnly, string? search, bool hasUserMatch, bool hasCustomerMatch, bool hasStoreMatch, Guid[] matchedUserIds, Guid[] matchedCustomerIds, Guid[] matchedStoreIds, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string baseSql =
            """
            FROM [ordering].Carts AS c
            WHERE (@CustomerId IS NULL OR c.CustomerId = @CustomerId)
              AND (
                    @OccupiedOnly = 0
                    OR EXISTS (
                        SELECT 1
                        FROM [ordering].CartItems AS i
                        WHERE i.CartId = c.Id)
                  )
              AND (
                    @EmptyOnly = 0
                    OR NOT EXISTS (
                        SELECT 1
                        FROM [ordering].CartItems AS i
                        WHERE i.CartId = c.Id)
                  )
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), c.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), c.UserId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), c.CustomerId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), c.StoreId) LIKE N'%' + @Search + N'%'
                    OR LOWER(ISNULL(c.CouponCodes, N'')) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@HasUserMatch = 1 AND c.UserId IN @UserIds)
                    OR (@HasCustomerMatch = 1 AND c.CustomerId IN @CustomerIds)
                    OR (@HasStoreMatch = 1 AND c.StoreId IN @StoreIds)
                  )
            """;
        var filterParameters = new
        {
            CustomerId = customerId,
            OccupiedOnly = occupiedOnly ? 1 : 0,
            EmptyOnly = emptyOnly ? 1 : 0,
            Search = search,
            HasUserMatch = hasUserMatch ? 1 : 0,
            HasCustomerMatch = hasCustomerMatch ? 1 : 0,
            HasStoreMatch = hasStoreMatch ? 1 : 0,
            UserIds = hasUserMatch ? matchedUserIds : [Guid.Empty],
            CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty],
            StoreIds = hasStoreMatch ? matchedStoreIds : [Guid.Empty]
        };

        int totalCount = await executor.ExecuteScalarAsync<int>(QueryConsistency.Strong, "ordering.admin.getadmincarts.count", $"SELECT COUNT(*) {baseSql};", filterParameters, cancellationToken);

        string dataSql =
            $"""
            SELECT
                c.Id AS {nameof(CartListRow.Id)},
                c.UserId AS {nameof(CartListRow.UserId)},
                c.CustomerId AS {nameof(CartListRow.CustomerId)},
                c.StoreId AS {nameof(CartListRow.StoreId)},
                (
                    SELECT COUNT(*)
                    FROM [ordering].CartItems AS i
                    WHERE i.CartId = c.Id
                ) AS {nameof(CartListRow.ItemCount)},
                c.CreatedAtUtc AS {nameof(CartListRow.CreatedAtUtc)},
                c.UpdatedAtUtc AS {nameof(CartListRow.UpdatedAtUtc)},
                c.CouponCodes AS {nameof(CartListRow.CouponCodes)}
            {baseSql}
            ORDER BY c.[UpdatedAtUtc] DESC, c.[Id] DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;
        var pagedParameters = new
        {
            filterParameters.CustomerId,
            filterParameters.OccupiedOnly,
            filterParameters.EmptyOnly,
            filterParameters.Search,
            filterParameters.HasUserMatch,
            filterParameters.HasCustomerMatch,
            filterParameters.HasStoreMatch,
            filterParameters.UserIds,
            filterParameters.CustomerIds,
            filterParameters.StoreIds,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };
        IReadOnlyList<GetAdminCartsQueryHandler.CartListRow> rows = await executor.QueryAsync<GetAdminCartsQueryHandler.CartListRow>(QueryConsistency.Strong, "ordering.admin.getadmincarts.page", dataSql, pagedParameters, cancellationToken);
        return (totalCount, rows);
    }

}
