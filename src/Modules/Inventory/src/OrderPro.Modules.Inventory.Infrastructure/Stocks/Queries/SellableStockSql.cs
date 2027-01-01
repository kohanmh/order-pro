namespace OrderPro.Modules.Inventory.Infrastructure.Stocks.Queries;
internal static class SellableStockSql
{
    internal const string RowAvailableS =
        """
        CASE
            WHEN s.[OnHandQuantity] - s.[ReservedQuantity] - s.[QuarantinedQuantity] < 0
            THEN CAST(0 AS decimal(12,2))
            ELSE s.[OnHandQuantity] - s.[ReservedQuantity] - s.[QuarantinedQuantity]
        END
        """;
}
