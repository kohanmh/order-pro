using OrderPro.BuildingBlocks.Domain;
#pragma warning disable S3453
#pragma warning disable CA1028
namespace OrderPro.Modules.Inventory.Domain.Distributor;

public sealed class DistributorOrderReservation : Entity<Guid>
{
    private DistributorOrderReservation()
    {
    }

    public Guid OrderLineId => Id;
    public Guid VendorOrderId { get; private set; }
    public Guid OrderId { get; private set; }
    public Guid StockId { get; private set; }
    public Guid ProductId { get; private set; }
    public Guid VendorBranchId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public decimal Quantity { get; private set; }
    public DistributorReservationState ReservationState { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? ClosedAtUtc { get; private set; }
    public Guid? ClosedBatchId { get; private set; }
    public string? CloseReason { get; private set; }
    public byte[] RowVersion { get; private set; } = [];
}
