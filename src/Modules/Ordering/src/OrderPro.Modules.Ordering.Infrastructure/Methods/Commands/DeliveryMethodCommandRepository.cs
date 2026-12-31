using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Ordering.Domain.DeliveryMethods;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Methods;

internal sealed class DeliveryMethodCommandRepository(CommandRepositoryContext<OrderingDbContext> context) : GenericCommandRepository<DeliveryMethod, Guid, OrderingDbContext>(context), IDeliveryMethodCommandRepository
{
    public override Task<DeliveryMethod?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<DeliveryMethod>(x => x.Id == id, cancellationToken);

    public Task<DeliveryMethod?> GetByCodeAsync(string code, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<DeliveryMethod>(x => x.Code == code, cancellationToken);

    public async Task<IReadOnlyList<DeliveryMethod>> ListAsync(CancellationToken cancellationToken = default) =>
        await LoadRelatedOrderedAsync<DeliveryMethod, bool>(c => c.IsActive, x => x.IsDefault, true, true, cancellationToken);

}
