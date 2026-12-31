namespace OrderPro.Modules.Ordering.Domain.DeliverySlots;

public interface IDeliverySlotCommandRepository : IGenericCommandRepository<DeliverySlot, Guid>
{
    Task<IReadOnlyList<DeliverySlot>> ListAsync(
        DateOnly? serviceDate,
        Guid? vendorBranchId,
        CancellationToken cancellationToken = default);

}
