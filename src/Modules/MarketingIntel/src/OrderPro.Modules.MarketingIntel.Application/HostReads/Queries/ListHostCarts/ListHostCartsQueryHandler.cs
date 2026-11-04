using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHostCarts;

internal sealed class ListHostCartsQueryHandler(IHostDirectory host)
    : IQueryHandler<ListHostCartsQuery, IReadOnlyList<HostCartResponse>>
{
    public async Task<Result<IReadOnlyList<HostCartResponse>>> Handle(
        ListHostCartsQuery request,
        CancellationToken cancellationToken) =>
        Result.Success(await host.ListCartsAsync(request.CustomerId, cancellationToken));
}
