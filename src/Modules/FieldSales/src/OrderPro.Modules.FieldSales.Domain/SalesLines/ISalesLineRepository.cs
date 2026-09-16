namespace OrderPro.Modules.FieldSales.Domain.SalesLines;

public interface ISalesLineRepository
{
    Task<SalesLine?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SalesLineProduct>> GetProductsAsync(Guid salesLineId, CancellationToken cancellationToken = default);

    void Insert(SalesLine salesLine);

    void InsertProduct(SalesLineProduct product);

    void RemoveProducts(IEnumerable<SalesLineProduct> products);

    void SetOriginalRowVersion(SalesLine salesLine, byte[] rowVersion);
}
