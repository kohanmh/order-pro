namespace OrderPro.Modules.Ordering.Domain.Shipments;

public interface IProductSubstitutionRepository
{
    Task<ProductSubstitution?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProductSubstitution>> ListAsync(CancellationToken cancellationToken = default);

    void Insert(ProductSubstitution substitution);
}
