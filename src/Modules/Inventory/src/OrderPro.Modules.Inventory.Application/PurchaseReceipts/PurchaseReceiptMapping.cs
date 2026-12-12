using OrderPro.Modules.Inventory.Domain.Documents;

namespace OrderPro.Modules.Inventory.Application.PurchaseReceipts;

internal static class PurchaseReceiptMapping
{
    internal static PurchaseReceiptResponse Map(
        ReceiptRow row,
        bool replayed = false,
        IReadOnlyDictionary<Guid, string>? vendorBranchNames = null)
    {
        string branchName = string.Empty;
        if (vendorBranchNames is not null
            && vendorBranchNames.TryGetValue(row.VendorBranchId, out string? found)
            && !string.IsNullOrWhiteSpace(found))
        {
            branchName = found;
        }

        return new(
            row.Id,
            row.ReceiptNumber,
            row.WarehouseId,
            row.VendorBranchId,
            row.Status,
            row.ReceivedAtUtc,
            row.PostedAtUtc,
            row.LineCount,
            Convert.ToBase64String(row.RowVersion),
            replayed,
            new PurchaseReceiptNamedRef(row.WarehouseId, row.WarehouseName ?? string.Empty),
            new PurchaseReceiptNamedRef(row.VendorBranchId, branchName));
    }

    internal static PurchaseReceiptResponse Map(PurchaseReceipt receipt, int lineCount, bool replayed) =>
        new(
            receipt.Id,
            receipt.ReceiptNumber,
            receipt.WarehouseId,
            receipt.VendorBranchId,
            receipt.Status.ToString(),
            receipt.ReceivedAtUtc,
            receipt.PostedAtUtc,
            lineCount,
            Convert.ToBase64String(receipt.RowVersion ?? []),
            replayed);

    internal sealed record ReceiptRow(
        Guid Id,
        string ReceiptNumber,
        Guid WarehouseId,
        Guid VendorBranchId,
        string Status,
        DateTime ReceivedAtUtc,
        DateTime? PostedAtUtc,
        int LineCount,
        byte[] RowVersion,
        string? WarehouseName = null);
}
