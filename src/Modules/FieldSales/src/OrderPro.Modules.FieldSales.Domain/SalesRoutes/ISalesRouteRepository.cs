namespace OrderPro.Modules.FieldSales.Domain.SalesRoutes;

public interface ISalesRouteRepository
{
    Task<SalesRoute?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default);

    void Insert(SalesRoute salesRoute);

    void Delete(SalesRoute salesRoute);

    void SetOriginalRowVersion(SalesRoute salesRoute, byte[] rowVersion);
}
