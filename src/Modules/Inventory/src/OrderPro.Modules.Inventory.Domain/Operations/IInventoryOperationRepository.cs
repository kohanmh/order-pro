namespace OrderPro.Modules.Inventory.Domain.Operations;

public interface IInventoryOperationRepository
{
    Task<InventoryOperation?> GetAsync(
        string operation,
        string key,
        CancellationToken cancellationToken = default);

    void Insert(InventoryOperation operation);
}
