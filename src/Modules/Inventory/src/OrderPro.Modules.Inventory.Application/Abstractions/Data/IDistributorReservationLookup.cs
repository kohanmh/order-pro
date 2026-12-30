namespace OrderPro.Modules.Inventory.Application.Abstractions.Data;

public interface IDistributorReservationLookup
{
    Task<bool> ExistsForOrderAsync(Guid orderId, CancellationToken cancellationToken = default);

    Task<bool> ExistsForOrderLineAsync(Guid orderLineId, CancellationToken cancellationToken = default);
}
