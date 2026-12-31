namespace OrderPro.Modules.Ordering.Domain.ProductSubstitutions;

public interface IProductSubstitutionCommandRepository : IGenericCommandRepository<ProductSubstitution, Guid>
{
    Task<IReadOnlyList<ProductSubstitution>> ListAsync(CancellationToken cancellationToken = default);

}
