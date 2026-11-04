using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts;

internal sealed class ListHostProductsQueryHandler(IHostDirectory host)
    : IQueryHandler<ListHostProductsQuery, PaginatedResult<HostProductResponse>>
{
    public async Task<Result<PaginatedResult<HostProductResponse>>> Handle(
        ListHostProductsQuery request,
        CancellationToken cancellationToken) =>
        await host.ListProductsAsync(request.Page, request.PageSize, request.SearchTerm, cancellationToken);
}
