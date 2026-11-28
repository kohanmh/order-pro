using OrderPro.Modules.Ordering.Domain.ReturnRequests;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Returns;

internal sealed class ReturnRequestRepository(OrderingDbContext context) : IReturnRequestRepository
{
    public Task<ReturnRequest?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.ReturnRequests.Include(x => x.Lines).FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public void Insert(ReturnRequest request) => context.ReturnRequests.Add(request);
}
