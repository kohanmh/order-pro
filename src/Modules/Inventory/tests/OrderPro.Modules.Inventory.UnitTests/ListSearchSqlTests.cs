using OrderPro.Modules.Inventory.Application.Movements.Queries.GetStockMovements;
using OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservations;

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

    private static string HandlerSource(params string[] relativeParts)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                [dir.FullName, "src", "Modules", "Inventory", "src", "OrderPro.Modules.Inventory.Application", .. relativeParts]);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException($"{relativeParts[^1]} not found from test output directory.");
    }
}
