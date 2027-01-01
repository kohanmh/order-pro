using OrderPro.Modules.MarketingIntel.Application.Deliveries.Queries;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Operational.Queries.ListDeliveries;

internal sealed class ListOperationalDeliveriesQueryHandler(IDeliveriesQueryRepository queries)
    : IQueryHandler<ListOperationalDeliveriesQuery, IReadOnlyList<OperationalRecord>>
{
    public async Task<Result<IReadOnlyList<OperationalRecord>>> Handle(
        ListOperationalDeliveriesQuery request,
        CancellationToken cancellationToken)
    {
        return Result.Success(await queries.ListOperationalDeliveriesAsync(cancellationToken));
    }
}
