using OrderPro.Modules.Inventory.Application.Maintenance.Queries.GetInventoryDiscrepancies;
using OrderPro.Modules.Inventory.Application.Movements.Queries.GetStockMovements;
using OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservations;
using OrderPro.Modules.Inventory.Application.Intelligence.Queries.GetIntelligenceStocks;

namespace OrderPro.Modules.Inventory.UnitTests;

public sealed class ListSearchSqlTests
{
    [Fact]
    public void Movements_and_reservations_queries_expose_SearchTerm()
    {
        Assert.Contains(
            nameof(GetStockMovementsQuery.SearchTerm),
            typeof(GetStockMovementsQuery).GetProperties().Select(property => property.Name));
        Assert.Contains(
            nameof(GetReservationsQuery.SearchTerm),
            typeof(GetReservationsQuery).GetProperties().Select(property => property.Name));
    }

    [Fact]
    public void Movements_search_uses_catalog_product_ids_and_warehouse_text()
    {
        string source = HandlerSource(
            "Movements",
            "Queries",
            "GetStockMovements",
            "GetStockMovementsQueryHandler.cs");

        Assert.Contains("SearchProductIdsAsync(term", source, StringComparison.Ordinal);
        Assert.Contains("w.[Name] LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("@HasSearch = 0", source, StringComparison.Ordinal);
        Assert.Contains("@HasProductMatch = 1 AND s.[ProductId] IN @ProductIds", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Reservations_search_uses_catalog_product_ids_and_warehouse_text()
    {
        Assert.Contains("@HasSearch = 0", GetReservationsSql.Filter, StringComparison.Ordinal);
        Assert.Contains("w.[Name] LIKE N'%' + @Search + N'%'", GetReservationsSql.Filter, StringComparison.Ordinal);
        Assert.Contains("w.[Code] LIKE N'%' + @Search + N'%'", GetReservationsSql.Filter, StringComparison.Ordinal);
        Assert.Contains("@Status IS NULL OR r.[Status] = @Status", GetReservationsSql.Filter, StringComparison.Ordinal);
        Assert.Contains("@HasProductMatch = 1 AND s.[ProductId] IN @ProductIds", GetReservationsSql.Filter, StringComparison.Ordinal);
        Assert.Contains(GetReservationsSql.Filter, GetReservationsSql.Count, StringComparison.Ordinal);
        Assert.Contains(GetReservationsSql.Filter, GetReservationsSql.List, StringComparison.Ordinal);
        Assert.Contains("OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY", GetReservationsSql.List, StringComparison.Ordinal);

        string handler = HandlerSource(
            "Reservations",
            "Queries",
            "GetReservations",
            "GetReservationsQueryHandler.cs");
        Assert.Contains("SearchProductIdsAsync(term", handler, StringComparison.Ordinal);
        Assert.Contains("PagingNormalizer.Normalize", handler, StringComparison.Ordinal);
    }

    [Fact]
    public void Discrepancies_search_ids_and_reason_after_the_existing_query()
    {
        string handler = HandlerSource(
            "Maintenance",
            "Queries",
            "GetInventoryDiscrepancies",
            "GetInventoryDiscrepanciesQueryHandler.cs");
        Assert.Contains(
            nameof(GetInventoryDiscrepanciesQuery.SearchTerm),
            typeof(GetInventoryDiscrepanciesQuery).GetProperties().Select(property => property.Name));
        Assert.Contains("PagingNormalizer.Normalize", handler, StringComparison.Ordinal);
        Assert.Contains("item.ProductId.ToString().Contains(term", handler, StringComparison.Ordinal);
        Assert.Contains("item.WarehouseId.ToString().Contains(term", handler, StringComparison.Ordinal);
        Assert.Contains("item.Reason?.Contains(term", handler, StringComparison.Ordinal);
        Assert.Contains("term.Length == 0", handler, StringComparison.Ordinal);
    }

    [Fact]
    public void Intelligence_stocks_search_before_the_existing_cap()
    {
        Assert.Contains(
            nameof(GetIntelligenceStocksQuery.SearchTerm),
            typeof(GetIntelligenceStocksQuery).GetProperties().Select(property => property.Name));

        string stocks = HandlerSource(
            "Intelligence",
            "Queries",
            "GetIntelligenceStocks",
            "GetIntelligenceStocksQueryHandler.cs");

        Assert.Contains("@WarehouseId IS NULL OR s.WarehouseId = @WarehouseId", stocks, StringComparison.Ordinal);
        Assert.Contains("@ProductId IS NULL OR s.ProductId = @ProductId", stocks, StringComparison.Ordinal);
        Assert.Contains("SearchProductIdsAsync(term, includeInactive: true", stocks, StringComparison.Ordinal);
        Assert.Contains("LOWER(w.Name) LIKE N'%' + LOWER(@Search) + N'%'", stocks, StringComparison.Ordinal);
        Assert.Contains("@HasSearch = 0", stocks, StringComparison.Ordinal);
    }

    private static string HandlerSource(params string[] relativeParts)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                [dir.FullName, "src", "Modules", "Inventory", "src", "OrderPro.Modules.Inventory.Application", .. relativeParts]);
            if (File.Exists(candidate))
            {
                string repository = Path.Combine(dir.FullName, "src", "Modules", "Inventory", "src", "OrderPro.Modules.Inventory.Infrastructure",
                    relativeParts[0], "Queries", relativeParts[0] + "QueryRepository.cs");
                return File.ReadAllText(candidate) + (File.Exists(repository) ? File.ReadAllText(repository) : string.Empty);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException($"{relativeParts[^1]} not found from test output directory.");
    }
}
