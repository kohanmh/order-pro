namespace OrderPro.Modules.Inventory.Domain.PurchaseReceipts;

public interface IPurchaseReceiptCommandRepository : IGenericCommandRepository<PurchaseReceipt, Guid>
{
    Task<PurchaseReceipt?> GetWithLinesAsync(Guid id, CancellationToken cancellationToken = default);
    void InsertLine(PurchaseReceiptLine line);
    void SetOriginalRowVersion(PurchaseReceipt receipt, byte[] rowVersion);
}
