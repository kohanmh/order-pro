using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Ordering.Domain.DriverLiabilities;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Modules.Ordering.Infrastructure.Returns;

internal sealed class DriverLiabilityCommandRepository(CommandRepositoryContext<OrderingDbContext> context) : GenericCommandRepository<DriverLiability, Guid, OrderingDbContext>(context), IDriverLiabilityCommandRepository
{
    public override Task<DriverLiability?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<DriverLiability>(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<DriverLiability>> ListAsync(
        Guid? driverId,
        DriverLiabilityStatus? status,
        CancellationToken cancellationToken = default)
    {
        return await LoadRelatedOrderedAsync<DriverLiability, DateTime>(x => (!driverId.HasValue || x.DriverId == driverId) && (!status.HasValue || x.Status == status), x => x.CreatedAtUtc, true, false, cancellationToken);
    }

}
