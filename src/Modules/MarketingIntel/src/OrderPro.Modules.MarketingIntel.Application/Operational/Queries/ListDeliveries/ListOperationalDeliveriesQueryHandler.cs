using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Operational.Queries.ListDeliveries;

internal sealed class ListOperationalDeliveriesQueryHandler(IMarketingIntelRepository store)
    : IQueryHandler<ListOperationalDeliveriesQuery, IReadOnlyList<OperationalRecord>>
{
    public async Task<Result<IReadOnlyList<OperationalRecord>>> Handle(
        ListOperationalDeliveriesQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ChannelDeliveryLog> rows = await store.ListDeliveriesAsync(cancellationToken);
        return rows
            .Select(item => new OperationalRecord(item.Id, "deliveries", item.Status.ToString(), item.UpdatedAtUtc))
            .ToArray();
    }
}
