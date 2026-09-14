namespace OrderPro.Modules.Catalog.Domain.Receipts;

public interface ICatalogMutationReceiptRepository
{
    Task<CatalogMutationReceipt?> GetByKeyAsync(string key, CancellationToken cancellationToken = default);
    void Insert(CatalogMutationReceipt receipt);
}
