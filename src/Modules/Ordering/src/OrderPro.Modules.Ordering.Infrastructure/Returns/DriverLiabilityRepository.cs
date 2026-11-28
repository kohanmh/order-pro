using OrderPro.Modules.Ordering.Domain.DriverLiabilities;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Returns;

internal sealed class DriverLiabilityRepository(OrderingDbContext context) : IDriverLiabilityRepository
{
    public Task<DriverLiability?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.DriverLiabilities.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<DriverLiability>> ListAsync(
        Guid? driverId,
        DriverLiabilityStatus? status,
        CancellationToken cancellationToken = default)
    {
        IQueryable<DriverLiability> query = context.DriverLiabilities.AsNoTracking();
        if (driverId.HasValue)
        {
            query = query.Where(x => x.DriverId == driverId.Value);
        }

        if (status.HasValue)
        {
            query = query.Where(x => x.Status == status.Value);
        }

        return await query.OrderByDescending(x => x.CreatedAtUtc).ToListAsync(cancellationToken);
    }

    public void Insert(DriverLiability liability) => context.DriverLiabilities.Add(liability);
}
