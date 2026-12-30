#pragma warning disable S3453
#pragma warning disable CA1028
namespace OrderPro.Modules.Inventory.Domain.Distributor;

public enum DistributorReservationState : byte
{
    Active = 0,
    Reconciled = 1,
    ReleasedByRejection = 2,
    ReleasedByCancellation = 3
}
