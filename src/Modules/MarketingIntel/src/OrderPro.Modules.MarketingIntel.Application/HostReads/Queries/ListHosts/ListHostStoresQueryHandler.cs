using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts;

internal sealed class ListHostStoresQueryHandler(IHostDirectory host)
    : IQueryHandler<ListHostStoresQuery, PaginatedResult<HostStoreResponse>>
{
    public async Task<Result<PaginatedResult<HostStoreResponse>>> Handle(
        ListHostStoresQuery request,
        CancellationToken cancellationToken) =>
        await host.ListStoresAsync(
            request.Page,
            request.PageSize,
            request.CustomerId,
            request.SearchTerm,
            cancellationToken);
}
