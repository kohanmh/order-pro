using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using OrderPro.Modules.FieldSales.Infrastructure.Database;

namespace OrderPro.Modules.FieldSales.Infrastructure.FieldSales;

internal sealed class AssistedOrderCommandRepository(CommandRepositoryContext<FieldSalesDbContext> context) : GenericCommandRepository<AssistedOrder, Guid, FieldSalesDbContext>(context), IAssistedOrderCommandRepository
{
    public override async Task<AssistedOrder?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<AssistedOrder>(x => x.Id == id, cancellationToken);

    public async Task<AssistedOrder?> GetByClientOperationAsync(
        string clientOperationId,
        CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<AssistedOrder>(
            x => x.ClientOperationId == clientOperationId,
            cancellationToken);

}
