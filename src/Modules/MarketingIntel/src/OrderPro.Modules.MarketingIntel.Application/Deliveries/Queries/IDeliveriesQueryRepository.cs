using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.MarketingIntel.Application.Operational.Queries;
namespace OrderPro.Modules.MarketingIntel.Application.Deliveries.Queries;

public interface IDeliveriesQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<OperationalRecord>> ListOperationalDeliveriesAsync(CancellationToken cancellationToken);
}
