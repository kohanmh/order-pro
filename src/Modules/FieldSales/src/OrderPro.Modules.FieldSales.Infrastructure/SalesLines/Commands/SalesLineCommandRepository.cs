using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using OrderPro.Modules.FieldSales.Infrastructure.Database;

namespace OrderPro.Modules.FieldSales.Infrastructure.FieldSales;

internal sealed class SalesLineCommandRepository(CommandRepositoryContext<FieldSalesDbContext> context) : GenericCommandRepository<SalesLine, Guid, FieldSalesDbContext>(context), ISalesLineCommandRepository
{
    public override async Task<SalesLine?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await FirstRelatedAsync<SalesLine>(x => x.Id == id, cancellationToken);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        ExistsAsync(x => x.Id == id, cancellationToken);

    public Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default) =>
        ExistsAsync(
            x => x.Code == code && (excludeId == null || x.Id != excludeId),
            cancellationToken);

    public async Task<IReadOnlyList<SalesLineProduct>> GetProductsAsync(
        Guid salesLineId,
        CancellationToken cancellationToken = default) =>
        await LoadRelatedAsync<SalesLineProduct>(x => x.SalesLineId == salesLineId, cancellationToken);

    public void InsertProduct(SalesLineProduct product) => AddRelated(product);

    public void RemoveProducts(IEnumerable<SalesLineProduct> products) =>
        RemoveRelatedRange(products);

    public void SetOriginalRowVersion(SalesLine salesLine, byte[] rowVersion) =>
        SetOriginalValue(salesLine, x => x.RowVersion, rowVersion);
}
