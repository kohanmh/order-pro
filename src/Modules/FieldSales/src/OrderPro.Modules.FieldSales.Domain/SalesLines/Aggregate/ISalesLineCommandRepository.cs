using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.SalesLines;

public interface ISalesLineCommandRepository : IGenericCommandRepository<SalesLine, Guid>
{
    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SalesLineProduct>> GetProductsAsync(Guid salesLineId, CancellationToken cancellationToken = default);

    void InsertProduct(SalesLineProduct product);

    void RemoveProducts(IEnumerable<SalesLineProduct> products);

    void SetOriginalRowVersion(SalesLine salesLine, byte[] rowVersion);
}
