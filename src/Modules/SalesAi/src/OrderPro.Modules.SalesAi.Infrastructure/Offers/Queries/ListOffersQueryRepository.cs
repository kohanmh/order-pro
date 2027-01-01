using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.SalesAi.Infrastructure.Database.Queries;
using OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOffers;

namespace OrderPro.Modules.SalesAi.Infrastructure.Offers.Queries;

internal sealed class ListOffersQueryRepository(IDapperQueryExecutor<SalesAiQueryModule> executor) : IListOffersQueryRepository
{
    public async Task<(int TotalCount, List<ListOffersRow> Rows)> ReadAsync(ListOffersQuery request, int page, int pageSize, string? search, bool hasCustomerMatch, bool hasStoreMatch, bool hasProductMatch, bool hasKindMatch, bool hasStatusMatch, Guid[] matchedCustomerIds, Guid[] matchedStoreIds, Guid[] matchedProductIds, string[] matchedKinds, string[] matchedStatuses, CancellationToken cancellationToken)
    {
        const string fromSql =
            """
            FROM [salesai].Offers AS o
            WHERE (@CustomerId IS NULL OR o.CustomerId = @CustomerId)
              AND (@StoreId IS NULL OR o.StoreId = @StoreId)
              AND (@UserId IS NULL OR o.UserId IS NULL OR o.UserId = @UserId)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), o.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), o.CustomerId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), o.StoreId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), o.ProductId) LIKE N'%' + @Search + N'%'
                    OR LOWER(o.OfferKind) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(o.Status) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@HasCustomerMatch = 1 AND o.CustomerId IN @CustomerIds)
                    OR (@HasStoreMatch = 1 AND o.StoreId IN @StoreIds)
                    OR (@HasProductMatch = 1 AND o.ProductId IN @ProductIds)
                    OR (@HasKindMatch = 1 AND o.OfferKind IN @Kinds)
                    OR (@HasStatusMatch = 1 AND o.Status IN @Statuses)
                  )
            """;
        var parameters = new
        {
            request.CustomerId,
            request.StoreId,
            request.UserId,
            Search = search,
            HasCustomerMatch = hasCustomerMatch ? 1 : 0,
            HasStoreMatch = hasStoreMatch ? 1 : 0,
            HasProductMatch = hasProductMatch ? 1 : 0,
            HasKindMatch = hasKindMatch ? 1 : 0,
            HasStatusMatch = hasStatusMatch ? 1 : 0,
            CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty],
            StoreIds = hasStoreMatch ? matchedStoreIds : [Guid.Empty],
            ProductIds = hasProductMatch ? matchedProductIds : [Guid.Empty],
            Kinds = hasKindMatch ? matchedKinds : [string.Empty],
            Statuses = hasStatusMatch ? matchedStatuses : [string.Empty],
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await executor.ExecuteScalarAsync<int>(QueryConsistency.Strong, "SalesAi.ListOffers.ExecuteScalarAsync", $"SELECT COUNT(*) {fromSql};", parameters, cancellationToken);

        const string dataSql =
            $"""
            SELECT
                o.Id,
                o.CustomerId,
                o.StoreId,
                o.ProductId,
                o.OfferKind,
                o.Status,
                o.SuggestedQuantity,
                o.Amount,
                o.DiscountPercent,
                o.ExpiresAtUtc,
                o.CreatedAtUtc
            {fromSql}
            ORDER BY o.CreatedAtUtc DESC, o.Id DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        var rows = (await executor.QueryAsync<ListOffersRow>(QueryConsistency.Strong, "SalesAi.ListOffers.QueryAsync",
                dataSql,
                parameters, cancellationToken)).ToList();
        return (totalCount, rows);
    }
}
