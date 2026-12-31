namespace OrderPro.Modules.Ordering.Domain.OrderExceptions;

public interface IOrderExceptionCommandRepository : IGenericCommandRepository<OrderException, Guid>
{
    Task<IReadOnlyList<OrderException>> ListAsync(CancellationToken cancellationToken = default);

}
