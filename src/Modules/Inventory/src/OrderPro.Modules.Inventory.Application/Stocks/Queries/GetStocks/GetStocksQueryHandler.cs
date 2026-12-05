using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Catalog;
using OrderPro.Modules.Inventory.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStocks;

internal sealed class GetStocksQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogClient catalog,
    IVendorBranchLookupClient vendorBranches)
    : IQueryHandler<GetStocksQuery, PaginatedResult<StockAdminResponse>>
{
    internal const string SelectSql =
        """
        SELECT
            s.Id,
            s.ProductId,
            s.WarehouseId,
            w.Name AS WarehouseName,
            s.OnHandQuantity AS OnHand,
            s.ReservedQuantity AS Reserved,
            s.QuarantinedQuantity AS Quarantined,
            CASE WHEN s.OnHandQuantity - s.ReservedQuantity - s.QuarantinedQuantity < 0
                THEN CAST(0 AS decimal(12,2))
                ELSE s.OnHandQuantity - s.ReservedQuantity - s.QuarantinedQuantity
            END AS Available,
            s.IsActive,
            s.RowVersion
        FROM [inventory].Stocks AS s
        INNER JOIN [inventory].Warehouses AS w ON w.Id = s.WarehouseId
        """;

    public async Task<Result<PaginatedResult<StockAdminResponse>>> Handle(
        GetStocksQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        Guid[] matchedProductIds = [];
        Guid[] matchedWarehouseIds = [];
        if (term.Length > 0)
        {
            matchedProductIds = [.. (await catalog.SearchProductIdsAsync(term, cancellationToken))
                .Where(id => id != Guid.Empty)
                .Distinct()];
            matchedWarehouseIds = await MatchWarehouseIdsAsync(
                connection,
                vendorBranches,
                term,
                cancellationToken);
        }

        bool hasSearch = term.Length > 0;
        bool hasProductMatch = matchedProductIds.Length > 0;
        bool hasWarehouseMatch = matchedWarehouseIds.Length > 0;

        const string filterSql =
            """
            WHERE (@WarehouseId IS NULL OR s.WarehouseId = @WarehouseId)
              AND (@ProductId IS NULL OR s.ProductId = @ProductId)
              AND (
                    @HasSearch = 0
                    OR (@HasProductMatch = 1 AND s.ProductId IN @ProductIds)
                    OR (@HasWarehouseMatch = 1 AND s.WarehouseId IN @WarehouseIds)
                  )
            """;

        var filter = new
        {
            request.WarehouseId,
            request.ProductId,
            HasSearch = hasSearch ? 1 : 0,
            HasProductMatch = hasProductMatch ? 1 : 0,
            HasWarehouseMatch = hasWarehouseMatch ? 1 : 0,
            ProductIds = hasProductMatch ? matchedProductIds : [Guid.Empty],
            WarehouseIds = hasWarehouseMatch ? matchedWarehouseIds : [Guid.Empty]
        };

        string countSql = $"SELECT COUNT(*) FROM [inventory].Stocks AS s {filterSql};";
        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(countSql, filter, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            {SelectSql}
            {filterSql}
            ORDER BY w.Name, s.ProductId, s.Id
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new
        {
            filter.WarehouseId,
            filter.ProductId,
            filter.HasSearch,
            filter.HasProductMatch,
            filter.HasWarehouseMatch,
            filter.ProductIds,
            filter.WarehouseIds,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        List<StockRow> rows = (await connection.QueryAsync<StockRow>(new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken))).AsList();
        IReadOnlyDictionary<Guid, ProductLookupDto> products = await LoadProductsAsync(
            catalog,
            rows.Select(row => row.ProductId),
            cancellationToken);
        var items = rows.Select(row => Map(row, products)).ToList();

        return new PaginatedResult<StockAdminResponse>(items, page, pageSize, totalCount);
    }

    internal static StockAdminResponse Map(
        StockRow row,
        IReadOnlyDictionary<Guid, ProductLookupDto>? products = null)
    {
        ProductLookupDto? product = null;
        products?.TryGetValue(row.ProductId, out product);

        return new StockAdminResponse(
            row.Id,
            row.OnHand,
            row.Reserved,
            row.Quarantined,
            row.Available,
            row.IsActive,
            Convert.ToBase64String(row.RowVersion),
            new StockProductRef(row.ProductId, product?.Name ?? string.Empty, product?.Sku ?? string.Empty),
            new StockNamedRef(row.WarehouseId, row.WarehouseName ?? string.Empty));
    }

    internal static async Task<IReadOnlyDictionary<Guid, ProductLookupDto>> LoadProductsAsync(
        ICatalogClient catalog,
        IEnumerable<Guid> productIds,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0)
        {
            return new Dictionary<Guid, ProductLookupDto>();
        }

        IReadOnlyList<ProductLookupDto> products = await catalog.GetProductsAsync(ids, cancellationToken);
        return products
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First());
    }

    private static async Task<Guid[]> MatchWarehouseIdsAsync(
        DbConnection connection,
        IVendorBranchLookupClient vendorBranches,
        string term,
        CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT w.Id, w.Name, w.Code, w.VendorBranchId
            FROM [inventory].Warehouses AS w
            """;

        List<WarehouseMatchRow> warehouses = (await connection.QueryAsync<WarehouseMatchRow>(new CommandDefinition(sql, cancellationToken: cancellationToken))).AsList();

        IReadOnlyList<VendorBranchLookupItem> branches = await vendorBranches.GetAsync(
            warehouses
                .Select(row => row.VendorBranchId)
                .Where(id => id is Guid branchId && branchId != Guid.Empty)
                .Select(id => id!.Value)
                .Distinct()
                .ToArray(),
            cancellationToken);

        var byId = branches
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First());

        return [.. warehouses
            .Where(row => Matches(row, byId, term))
            .Select(row => row.Id)
            .Distinct()];
    }

    private static bool Matches(
        WarehouseMatchRow row,
        Dictionary<Guid, VendorBranchLookupItem> branches,
        string term)
    {
        if (Contains(row.Name, term) || Contains(row.Code, term))
        {
            return true;
        }

        if (row.VendorBranchId is not Guid branchId || branchId == Guid.Empty)
        {
            return false;
        }

        if (!branches.TryGetValue(branchId, out VendorBranchLookupItem? branch))
        {
            return false;
        }

        return Contains(branch.Name, term) || Contains(branch.VendorName, term);
    }

    private static bool Contains(string? value, string term) =>
        !string.IsNullOrWhiteSpace(value)
        && value.Contains(term, StringComparison.CurrentCultureIgnoreCase);

    internal sealed record StockRow(
        Guid Id,
        Guid ProductId,
        Guid WarehouseId,
        string? WarehouseName,
        decimal OnHand,
        decimal Reserved,
        decimal Quarantined,
        decimal Available,
        bool IsActive,
        byte[] RowVersion);

    private sealed record WarehouseMatchRow(Guid Id, string Name, string Code, Guid? VendorBranchId);
}
