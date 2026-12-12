using OrderPro.Modules.Inventory.Domain.Documents;

namespace OrderPro.Modules.Inventory.Application.Transfers;

internal static class StockTransferMapping
{
    internal static StockTransferResponse Map(TransferRow row, bool replayed = false) =>
        new(
            row.Id,
            row.TransferNumber,
            row.SourceWarehouseId,
            row.DestinationWarehouseId,
            row.Status,
            row.DispatchedAtUtc,
            row.ReceivedAtUtc,
            row.LineCount,
            Convert.ToBase64String(row.RowVersion),
            replayed,
            new StockTransferNamedRef(row.SourceWarehouseId, row.SourceWarehouseName ?? string.Empty),
            new StockTransferNamedRef(row.DestinationWarehouseId, row.DestinationWarehouseName ?? string.Empty));

    internal static StockTransferResponse Map(StockTransfer transfer, int lineCount, bool replayed) =>
        new(
            transfer.Id,
            transfer.TransferNumber,
            transfer.SourceWarehouseId,
            transfer.DestinationWarehouseId,
            transfer.Status.ToString(),
            transfer.DispatchedAtUtc,
            transfer.ReceivedAtUtc,
            lineCount,
            Convert.ToBase64String(transfer.RowVersion ?? []),
            replayed);

    internal sealed record TransferRow(
        Guid Id,
        string TransferNumber,
        Guid SourceWarehouseId,
        Guid DestinationWarehouseId,
        string Status,
        DateTime? DispatchedAtUtc,
        DateTime? ReceivedAtUtc,
        int LineCount,
        byte[] RowVersion,
        string? SourceWarehouseName = null,
        string? DestinationWarehouseName = null);
}
