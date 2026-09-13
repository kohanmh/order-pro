using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Infrastructure.Database;

namespace OrderPro.Modules.FieldSales.Infrastructure.SalesRoutes;

internal sealed class SalesRouteRepository(FieldSalesDbContext context) : ISalesRouteRepository
{
    public async Task<SalesRoute?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.SalesRoutes.FindAsync([id], cancellationToken);

    public void Insert(SalesRoute salesRoute) => context.SalesRoutes.Add(salesRoute);

    public void Delete(SalesRoute salesRoute) => context.SalesRoutes.Remove(salesRoute);
}