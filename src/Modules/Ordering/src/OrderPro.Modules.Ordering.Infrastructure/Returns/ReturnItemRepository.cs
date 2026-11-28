using OrderPro.Modules.Ordering.Domain.ReturnItems;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Returns;

internal sealed class ReturnItemRepository(OrderingDbContext context) : IReturnItemRepository
{
    public async Task<IReadOnlyList<ReturnItem>> ListByReturnAsync(
        Guid returnRequestId,
        CancellationToken cancellationToken = default) =>
        await context.ReturnItems.Where(x => x.ReturnRequestId == returnRequestId).ToListAsync(cancellationToken);

    public void Insert(ReturnItem item) => context.ReturnItems.Add(item);
}
