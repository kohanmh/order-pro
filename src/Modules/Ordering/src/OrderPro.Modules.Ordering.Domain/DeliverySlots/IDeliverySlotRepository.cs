

namespace OrderPro.Modules.Ordering.Domain.DeliverySlots;

public interface IDeliverySlotRepository
{
    Task<DeliverySlot?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DeliverySlot>> ListAsync(
        DateOnly? serviceDate,
        Guid? vendorBranchId,
        CancellationToken cancellationToken = default);

    void Insert(DeliverySlot slot);
}
