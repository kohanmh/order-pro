namespace OrderPro.Modules.FieldSales.Domain.SalesRoutes;

public interface ISalesRouteRepository
{
    Task<SalesRoute?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    void Insert(SalesRoute salesRoute);
    void Delete(SalesRoute salesRoute);
}
