#pragma warning disable CA1028
namespace OrderPro.Modules.Ordering.Domain.Orders;

public enum InventoryReservationMode : byte
{
    LegacyAsync = 0,
    DistributorAtomic = 1
}
