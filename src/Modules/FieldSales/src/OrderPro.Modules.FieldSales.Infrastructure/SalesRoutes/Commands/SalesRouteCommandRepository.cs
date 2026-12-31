using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using OrderPro.Modules.FieldSales.Infrastructure.Database;

namespace OrderPro.Modules.FieldSales.Infrastructure.SalesRoutes;

internal sealed class SalesRouteCommandRepository(CommandRepositoryContext<FieldSalesDbContext> context) : GenericCommandRepository<SalesRoute, Guid, FieldSalesDbContext>(context), ISalesRouteCommandRepository
{
    public override async Task<SalesRoute?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<SalesRoute>(x => x.Id == id, cancellationToken);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        ExistsAsync(x => x.Id == id, cancellationToken);

    public Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default) =>
        ExistsAsync(
            x => x.Code == code && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public void SetOriginalRowVersion(SalesRoute salesRoute, byte[] rowVersion) =>
        SetOriginalValue(salesRoute, x => x.RowVersion, rowVersion);
}
