namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.Shared;

/// <summary>
/// Sellable quantity of one stock row: max(0, on-hand - reserved - quarantine).
/// Flooring happens per row, before any warehouse sum. Write reservation keeps
/// the domain formula and is not rewritten here.
/// </summary>
internal static class SellableStockSql
{
    internal const int MaxBulkPairs = 500;

    internal const string RowAvailableS =
        """
        CASE
            WHEN s.[OnHandQuantity] - s.[ReservedQuantity] - s.[QuarantinedQuantity] < 0
            THEN CAST(0 AS decimal(12,2))
            ELSE s.[OnHandQuantity] - s.[ReservedQuantity] - s.[QuarantinedQuantity]
        END
        """;
}
