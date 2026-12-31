using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.SalesRoutes;

public interface IAssistedOrderCommandRepository : IGenericCommandRepository<AssistedOrder, Guid>
{
    Task<AssistedOrder?> GetByClientOperationAsync(string clientOperationId, CancellationToken cancellationToken = default);

}
