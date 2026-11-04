using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts;

internal sealed class ListHostStockQueryHandler(IHostDirectory host)
    : IQueryHandler<ListHostStockQuery, IReadOnlyList<HostStockResponse>>
{
    public async Task<Result<IReadOnlyList<HostStockResponse>>> Handle(
        ListHostStockQuery request,
        CancellationToken cancellationToken) =>
        Result.Success(await host.ListStockAsync(request.ProductId, cancellationToken));
}
