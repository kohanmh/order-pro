using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Ordering.Domain.ProductSubstitutions;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Shipments;

internal sealed class ProductSubstitutionCommandRepository(CommandRepositoryContext<OrderingDbContext> context) : GenericCommandRepository<ProductSubstitution, Guid, OrderingDbContext>(context), IProductSubstitutionCommandRepository
{
    public override Task<ProductSubstitution?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<ProductSubstitution>(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ProductSubstitution>> ListAsync(CancellationToken cancellationToken = default) =>
        await LoadRelatedTopAsync<ProductSubstitution>(250, false, cancellationToken);

}
