namespace OrderPro.Modules.Inventory.Domain.Documents;

public interface IInventoryOperationRepository
{
    Task<InventoryOperation?> GetAsync(
        string operation,
        string key,
        CancellationToken cancellationToken = default);

    void Insert(InventoryOperation operation);
}
