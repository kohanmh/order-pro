namespace OrderPro.Modules.Catalog.Domain.Receipts;

public interface ICatalogMutationReceiptRepository
{
    Task<CatalogMutationReceipt?> GetByKeyAsync(string key, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CatalogMutationReceipt>> GetByKeysAsync(
        IReadOnlyCollection<string> keys,
        CancellationToken cancellationToken = default);

    void Insert(CatalogMutationReceipt receipt);
}
