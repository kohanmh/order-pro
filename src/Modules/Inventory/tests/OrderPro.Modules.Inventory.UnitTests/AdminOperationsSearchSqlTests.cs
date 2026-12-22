using OrderPro.Modules.Inventory.Application.CycleCounts.Queries.GetCycleCounts;
using OrderPro.Modules.Inventory.Application.Lots.Queries.GetLots;
using OrderPro.Modules.Inventory.Application.PurchaseReceipts.Queries.GetPurchaseReceipts;
using OrderPro.Modules.Inventory.Application.Transfers.Queries.GetStockTransfers;

namespace OrderPro.Modules.Inventory.UnitTests;

public sealed class AdminOperationsSearchSqlTests
{
    [Fact]
    public void Lots_receipts_transfers_and_cycle_counts_expose_SearchTerm()
    {
        Assert.Contains(nameof(GetLotsQuery.SearchTerm), Names<GetLotsQuery>());
        Assert.Contains(nameof(GetPurchaseReceiptsQuery.SearchTerm), Names<GetPurchaseReceiptsQuery>());
        Assert.Contains(nameof(GetStockTransfersQuery.SearchTerm), Names<GetStockTransfersQuery>());
        Assert.Contains(nameof(GetCycleCountsQuery.SearchTerm), Names<GetCycleCountsQuery>());
    }

    [Fact]
    public void Lots_search_uses_lot_warehouse_status_and_catalog_product_ids()
    {
        string source = Source("Lots", "Queries", "GetLots", "GetLotsQueryHandler.cs");
        Assert.Contains("SearchProductIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("l.LotNumber LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("@WarehouseId IS NULL OR l.WarehouseId = @WarehouseId", source, StringComparison.Ordinal);
        Assert.Contains("@Status IS NULL OR l.Status = @Status", source, StringComparison.Ordinal);
        Assert.Contains("@HasProductMatch = 1 AND l.ProductId IN @ProductIds", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Receipts_search_uses_number_warehouse_status_and_vendor_branch_ids()
    {
        string source = Source(
            "PurchaseReceipts",
            "Queries",
            "GetPurchaseReceipts",
            "GetPurchaseReceiptsQueryHandler.cs");
        Assert.Contains("SearchVendorBranchIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("r.[ReceiptNumber] LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("@WarehouseId IS NULL OR r.[WarehouseId] = @WarehouseId", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {fromSql}", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Transfers_and_cycle_counts_search_keeps_status_and_warehouse_filters()
    {
        string transfers = Source("Transfers", "Queries", "GetStockTransfers", "GetStockTransfersQueryHandler.cs");
        Assert.Contains("t.[TransferNumber] LIKE N'%' + @Search + N'%'", transfers, StringComparison.Ordinal);
        Assert.Contains("@WarehouseId IS NULL", transfers, StringComparison.Ordinal);
        Assert.Contains("ORDER BY t.[CreatedAtUtc] DESC", transfers, StringComparison.Ordinal);

        string counts = Source("CycleCounts", "Queries", "GetCycleCounts", "GetCycleCountsQueryHandler.cs");
        Assert.Contains("c.[CountNumber] LIKE N'%' + @Search + N'%'", counts, StringComparison.Ordinal);
        Assert.Contains("@Status IS NULL OR c.[Status] = @Status", counts, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {fromSql}", counts, StringComparison.Ordinal);
    }

    private static IEnumerable<string> Names<T>() =>
        typeof(T).GetProperties().Select(property => property.Name);

    private static string Source(params string[] relativeParts)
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
