namespace OrderPro.Modules.Inventory.Domain.PurchaseReceipts;

public interface IPurchaseReceiptRepository
{
    Task<PurchaseReceipt?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PurchaseReceipt?> GetWithLinesAsync(Guid id, CancellationToken cancellationToken = default);
    void Insert(PurchaseReceipt receipt);
    void InsertLine(PurchaseReceiptLine line);
    void SetOriginalRowVersion(PurchaseReceipt receipt, byte[] rowVersion);
}
