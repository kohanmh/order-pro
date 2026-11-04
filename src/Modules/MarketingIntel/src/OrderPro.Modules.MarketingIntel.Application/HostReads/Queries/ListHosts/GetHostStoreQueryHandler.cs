using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts;

internal sealed class GetHostStoreQueryHandler(IHostDirectory host)
    : IQueryHandler<GetHostStoreQuery, HostStoreResponse>
{
    public async Task<Result<HostStoreResponse>> Handle(GetHostStoreQuery request, CancellationToken cancellationToken)
    {
        HostStoreResponse? item = await host.GetStoreAsync(request.Id, cancellationToken);
        return item is null
            ? Result.Failure<HostStoreResponse>(MarketingIntelErrors.NotFound)
            : item;
    }
}
