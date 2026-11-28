

namespace OrderPro.Modules.Ordering.Domain.OrderExceptions;

public interface IOrderExceptionRepository
{
    Task<IReadOnlyList<OrderException>> ListAsync(CancellationToken cancellationToken = default);

    void Insert(OrderException exception);
}
