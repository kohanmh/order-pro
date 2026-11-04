using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts;

internal sealed class ListHostCustomersQueryHandler(IHostDirectory host)
    : IQueryHandler<ListHostCustomersQuery, PaginatedResult<HostCustomerResponse>>
{
    public async Task<Result<PaginatedResult<HostCustomerResponse>>> Handle(
        ListHostCustomersQuery request,
        CancellationToken cancellationToken) =>
        await host.ListCustomersAsync(request.Page, request.PageSize, request.SearchTerm, cancellationToken);
}
