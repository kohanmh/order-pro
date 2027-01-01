using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.PublicApi.Intelligence;

public interface IOrderingIntelligenceApi
{
    Task<Result<IReadOnlyList<OrderingIntelligenceOrder>>> ListOrdersAsync(Guid? customerId, CancellationToken cancellationToken);

    Task<Result<OrderingIntelligenceOrder>> GetOrderAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<OrderingIntelligenceEconomics>> GetOrderEconomicsAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<OrderingIntelligenceCart>>> ListCartsAsync(Guid? customerId, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<OrderingIntelligenceStat>>> ListStatsAsync(int days, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<OrderingIntelligenceCount>>> CountOrdersAsync(IReadOnlyList<Guid> customerIds, int days, CancellationToken cancellationToken);
}
