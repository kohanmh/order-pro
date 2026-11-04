using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts;

internal sealed class ListHostOrdersQueryHandler(IHostDirectory host)
    : IQueryHandler<ListHostOrdersQuery, IReadOnlyList<HostOrderResponse>>
{
    public async Task<Result<IReadOnlyList<HostOrderResponse>>> Handle(
        ListHostOrdersQuery request,
        CancellationToken cancellationToken) =>
        Result.Success(await host.ListOrdersAsync(request.CustomerId, request.StoreId, cancellationToken));
}
