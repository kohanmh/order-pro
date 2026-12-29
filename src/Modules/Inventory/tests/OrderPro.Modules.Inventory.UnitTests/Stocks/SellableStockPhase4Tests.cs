using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetAvailableStock;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.UnitTests.Stocks;

public sealed class SellableStockPhase4Tests
{
    [Theory]
    [InlineData(10, 2, 1, 7)]
    [InlineData(10, 10, 0, 0)]
    [InlineData(10, 0, 10, 0)]
    [InlineData(5, 4, 4, 0)]
    [InlineData(-3, 0, 0, 0)]
    [InlineData(4, 0, 0, 4)]
    public void Domain_sellable_quantity_floors_at_zero(
        decimal onHand,
        decimal reserved,
        decimal quarantined,
        decimal expected)
    {
        Assert.Equal(expected, Math.Max(0, onHand - reserved - quarantined));
        Assert.Equal(
            "Math.Max(0, OnHandQuantity - ReservedQuantity - QuarantinedQuantity)",
            ReadDomainFormula());
    }

    [Fact]
    public void Read_queries_share_one_sql_floor_and_bulk_is_a_set_query()
    {
        string bulk = Read(
            "src", "Modules", "Inventory", "src", "OrderPro.Modules.Inventory.Application",
            "Stocks", "Queries", "GetBulkAvailableStock", "GetBulkAvailableStockQueryHandler.cs");
        string single = Read(
            "src", "Modules", "Inventory", "src", "OrderPro.Modules.Inventory.Application",
            "Stocks", "Queries", "GetAvailableStock", "GetAvailableStockQueryHandler.cs");
        string store = Read(
            "src", "Modules", "Inventory", "src", "OrderPro.Modules.Inventory.Application",
            "Stocks", "Queries", "GetStoreProductAvailability", "GetStoreProductAvailabilityQueryHandler.cs");
        string storeMany = Read(
            "src", "Modules", "Inventory", "src", "OrderPro.Modules.Inventory.Application",
            "Stocks", "Queries", "GetStoreProductsAvailability", "GetStoreProductsAvailabilityQueryHandler.cs");
        string shared = Read(
            "src", "Modules", "Inventory", "src", "OrderPro.Modules.Inventory.Application",
            "Stocks", "Queries", "Shared", "SellableStockSql.cs");

        Assert.Contains("SellableStockSql.RowAvailableS", bulk, StringComparison.Ordinal);
        Assert.Contains("SellableStockSql.RowAvailableS", single, StringComparison.Ordinal);
        Assert.Contains("SellableStockSql.RowAvailableS", store, StringComparison.Ordinal);
        Assert.Contains("SellableStockSql.RowAvailableS", storeMany, StringComparison.Ordinal);
        Assert.Contains("s.[OnHandQuantity] - s.[ReservedQuantity] - s.[QuarantinedQuantity]", shared, StringComparison.Ordinal);
        Assert.Contains("OPENJSON(@Items)", bulk, StringComparison.Ordinal);
        Assert.DoesNotContain("QuerySingleOrDefaultAsync", bulk, StringComparison.Ordinal);
        Assert.DoesNotContain("foreach (BulkAvailableStockItem", bulk, StringComparison.Ordinal);
        Assert.Contains("s.[IsActive] = 1", bulk, StringComparison.Ordinal);
        Assert.Contains("MaxBulkPairs = 500", shared, StringComparison.Ordinal);
    }

    [Fact]
    public void Purchase_and_storefront_do_not_query_stock_once_per_item()
    {
        string add = Read(
            "src", "Modules", "Ordering", "src", "OrderPro.Modules.Ordering.Application",
            "Carts", "Commands", "AddProductsToCart", "AddProductsToCartCommandHandler.cs");
        string reorder = Read(
            "src", "Modules", "Ordering", "src", "OrderPro.Modules.Ordering.Application",
            "Orders", "Commands", "ReorderOrder", "ReorderOrderCommandHandler.cs");
        string suggestions = Read(
            "src", "Modules", "Ordering", "src", "OrderPro.Modules.Ordering.Application",
            "Carts", "Queries", "GetCartDiscountSuggestions", "GetCartDiscountSuggestionsQueryHandler.cs");
        string storefront = Read(
            "src", "Modules", "Catalog", "src", "OrderPro.Modules.Catalog.Application",
            "Products", "Queries", "Shared", "StorefrontStock.cs");
        string api = Read(
            "src", "Modules", "Inventory", "src", "OrderPro.Modules.Inventory.Infrastructure",
            "PublicApi", "InventoryApi.cs");

        Assert.Contains("LookupAvailableQuantitiesAsync", add, StringComparison.Ordinal);
        Assert.DoesNotContain("GetAvailableQuantityAsync", add, StringComparison.Ordinal);
        Assert.Contains("LookupAvailableQuantitiesAsync", reorder, StringComparison.Ordinal);
        Assert.DoesNotContain("GetAvailableQuantityAsync", reorder, StringComparison.Ordinal);
        Assert.Contains("LookupAvailableQuantitiesAsync", suggestions, StringComparison.Ordinal);
        Assert.Contains("GetPositiveStockMapResultAsync", storefront, StringComparison.Ordinal);
        Assert.Contains("BranchRequired", api, StringComparison.Ordinal);
        Assert.DoesNotContain("Task.WhenAll", api, StringComparison.Ordinal);
        Assert.Contains("QuantityOrFailure", add, StringComparison.Ordinal);
        Assert.Contains("QuantityOrFailure", reorder, StringComparison.Ordinal);
    }

    [Fact]
    public void Customer_card_and_assistant_model_text_do_not_expose_branch_quantity()
    {
        string card = Read(
            "src", "Modules", "Catalog", "src", "OrderPro.Modules.Catalog.Application",
            "Products", "Queries", "Shared", "CatalogProductComposer.cs");
        Assert.Contains("InStock", card, StringComparison.Ordinal);
        Assert.DoesNotContain("AvailableQuantity", card, StringComparison.Ordinal);
        Assert.DoesNotContain("OnHand", card, StringComparison.Ordinal);

        string privacy = Read(
            "src", "Modules", "Assistant", "src", "OrderPro.Modules.Assistant.Application",
            "Assistant", "AssistantStockPrivacy.cs");
        Assert.Contains("availableQuantity", privacy, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Reservation_write_path_still_uses_domain_available_quantity()
    {
        string reserve = Read(
            "src", "Modules", "Inventory", "src", "OrderPro.Modules.Inventory.Application",
            "Reservations", "Commands", "ReserveStock", "ReserveStockCommandHandler.cs");
        Assert.Contains("stock.Reserve", reserve, StringComparison.Ordinal);
        Assert.Contains("ExecuteSerializableAsync", reserve, StringComparison.Ordinal);
        Assert.DoesNotContain("SellableStockSql", reserve, StringComparison.Ordinal);
    }

    [Fact]
    public void Missing_bulk_row_is_distinct_from_zero_stock()
    {
        var missing = new AvailableStockResponse(Guid.NewGuid(), Guid.NewGuid(), 0, 0, 0, 0, Found: false);
        var zero = new AvailableStockResponse(missing.ProductId, missing.WarehouseId, 0, 0, 0, 0, Found: true);
        Assert.False(missing.Found);
        Assert.True(zero.Found);
        Assert.Equal(0, zero.Available);
        Assert.Equal("Stocks.NotFound", StockErrors.StockNotFound.Code);
    }

    private static string ReadDomainFormula()
    {
        string stock = Read(
            "src", "Modules", "Inventory", "src", "OrderPro.Modules.Inventory.Domain",
            "Stock", "Stock.cs");
        int start = stock.IndexOf("AvailableQuantity =>", StringComparison.Ordinal);
        int end = stock.IndexOf(';', start);
        return stock[start..end].Replace("AvailableQuantity => ", string.Empty, StringComparison.Ordinal).Trim();
    }

    private static string Read(params string[] parts)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine([dir.FullName, .. parts]);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException(string.Join('/', parts));
    }
}
