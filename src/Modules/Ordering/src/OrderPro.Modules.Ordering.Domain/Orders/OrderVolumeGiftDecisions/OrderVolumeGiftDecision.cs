namespace OrderPro.Modules.Ordering.Domain.Orders.OrderVolumeGiftDecisions;

/// <summary>
/// Trace of the gift that was confirmed, or of an explicit waiver, on the order.
/// </summary>
public sealed class OrderVolumeGiftDecision : Entity
{
    private OrderVolumeGiftDecision()
    {
    }

    private OrderVolumeGiftDecision(
        Guid id,
        Guid orderId,
        Guid vendorBranchId,
        Guid discountId,
        Guid tierId,
        Guid? optionId,
        bool waived) : base(id)
    {
        OrderId = orderId;
        VendorBranchId = vendorBranchId;
        DiscountId = discountId;
        TierId = tierId;
        OptionId = optionId;
        Waived = waived;
    }

    public Guid OrderId { get; private set; }
    public Guid VendorBranchId { get; private set; }
    public Guid DiscountId { get; private set; }
    public Guid TierId { get; private set; }
    public Guid? OptionId { get; private set; }
    public bool Waived { get; private set; }

    public static OrderVolumeGiftDecision Confirmed(
        Guid orderId,
        Guid vendorBranchId,
        Guid discountId,
        Guid tierId,
        Guid? optionId,
        bool waived) =>
        new(Guid.NewGuid(), orderId, vendorBranchId, discountId, tierId, waived ? null : optionId, waived);
}
