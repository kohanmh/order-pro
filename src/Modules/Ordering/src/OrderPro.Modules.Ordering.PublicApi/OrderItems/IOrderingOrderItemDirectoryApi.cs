using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.PublicApi.OrderItems;

public interface IOrderingOrderItemDirectoryApi
{
    Task<Result<IReadOnlyList<OrderingOrderItemDirectoryRow>>> ListForOrderAsync(Guid orderId, CancellationToken cancellationToken);
    Task<Result<IReadOnlyList<OrderingOrderItemDirectoryRow>>> GetByIdsAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken);
}

public sealed record OrderingOrderItemDirectoryRow(Guid Id, Guid OrderId, Guid ProductId, string ProductNameSnapshot, int Quantity, long UnitPriceMinorUnits);