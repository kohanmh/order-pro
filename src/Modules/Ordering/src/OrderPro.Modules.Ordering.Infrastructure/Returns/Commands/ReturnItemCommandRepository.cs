using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Ordering.Domain.ReturnItems;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Returns;

internal sealed class ReturnItemCommandRepository(CommandRepositoryContext<OrderingDbContext> context) : GenericCommandRepository<ReturnItem, Guid, OrderingDbContext>(context), IReturnItemCommandRepository
{
    public async Task<IReadOnlyList<ReturnItem>> ListByReturnAsync(
        Guid returnRequestId,
        CancellationToken cancellationToken = default) =>
        await LoadRelatedAsync<ReturnItem>(x => x.ReturnRequestId == returnRequestId, cancellationToken);

}
