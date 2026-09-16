using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Infrastructure.Database;

namespace OrderPro.Modules.FieldSales.Infrastructure.SalesRoutes;

internal sealed class SalesRouteRepository(FieldSalesDbContext context) : ISalesRouteRepository
{
    public async Task<SalesRoute?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.SalesRoutes.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.SalesRoutes.AnyAsync(x => x.Id == id, cancellationToken);

    public Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default) =>
        context.SalesRoutes.AnyAsync(
            x => x.Code == code && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public void Insert(SalesRoute salesRoute) => context.SalesRoutes.Add(salesRoute);

    public void Delete(SalesRoute salesRoute) => context.SalesRoutes.Remove(salesRoute);

    public void SetOriginalRowVersion(SalesRoute salesRoute, byte[] rowVersion) =>
        context.Entry(salesRoute).Property(x => x.RowVersion).OriginalValue = rowVersion;
}
