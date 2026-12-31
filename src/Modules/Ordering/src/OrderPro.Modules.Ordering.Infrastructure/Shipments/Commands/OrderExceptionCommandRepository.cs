using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Ordering.Domain.OrderExceptions;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Shipments;

internal sealed class OrderExceptionCommandRepository(CommandRepositoryContext<OrderingDbContext> context) : GenericCommandRepository<OrderException, Guid, OrderingDbContext>(context), IOrderExceptionCommandRepository
{
    public async Task<IReadOnlyList<OrderException>> ListAsync(CancellationToken cancellationToken = default) =>
        await LoadRelatedTopAsync<OrderException>(250, false, cancellationToken);

}
