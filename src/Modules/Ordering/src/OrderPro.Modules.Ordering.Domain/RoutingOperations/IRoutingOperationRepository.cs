

namespace OrderPro.Modules.Ordering.Domain.RoutingOperations;

public interface IRoutingOperationRepository
{
    Task<RoutingOperation?> GetAsync(
        string operation,
        string idempotencyKey,
        CancellationToken cancellationToken = default);

    void Insert(RoutingOperation operation);
}
