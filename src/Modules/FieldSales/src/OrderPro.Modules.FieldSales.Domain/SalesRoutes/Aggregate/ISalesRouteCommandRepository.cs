using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.SalesRoutes;

public interface ISalesRouteCommandRepository : IGenericCommandRepository<SalesRoute, Guid>
{
    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default);

    void SetOriginalRowVersion(SalesRoute salesRoute, byte[] rowVersion);
}
