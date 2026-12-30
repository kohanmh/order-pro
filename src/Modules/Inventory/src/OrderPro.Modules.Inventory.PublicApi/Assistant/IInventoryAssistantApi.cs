using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Inventory.PublicApi;

public interface IInventoryAssistantApi
{
    Task<Result<InventoryAssistantIncoming>> GetCustomerIncomingAsync(Guid? productId, CancellationToken cancellationToken);
    Task<Result<IReadOnlyList<InventoryCustomerAvailability>>> GetCustomerAvailabilityAsync(Guid storeId, Guid? vendorBranchId,
        IReadOnlyList<Guid> productIds, CancellationToken cancellationToken);
    Task<Result<InventoryAssistantAvailability>> GetAdminAvailabilityAsync(Guid productId, CancellationToken cancellationToken);
}
