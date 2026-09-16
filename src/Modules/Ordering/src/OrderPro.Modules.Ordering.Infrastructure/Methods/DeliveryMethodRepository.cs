using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Ordering.Domain.Methods;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Methods;

internal sealed class DeliveryMethodRepository(OrderingDbContext context) : IDeliveryMethodRepository
{
    public Task<DeliveryMethod?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.DeliveryMethods.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<DeliveryMethod?> GetByCodeAsync(string code, CancellationToken cancellationToken = default) =>
        context.DeliveryMethods.FirstOrDefaultAsync(x => x.Code == code, cancellationToken);

    public async Task<IReadOnlyList<DeliveryMethod>> ListAsync(CancellationToken cancellationToken = default) =>
        await context.DeliveryMethods
            .OrderByDescending(x => x.IsDefault)
            .ThenBy(x => x.SortOrder)
            .ToListAsync(cancellationToken);

    public void Insert(DeliveryMethod method) => context.DeliveryMethods.Add(method);
}
