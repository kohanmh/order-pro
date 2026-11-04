using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts;

internal sealed class GetHostOrderQueryHandler(IHostDirectory host)
    : IQueryHandler<GetHostOrderQuery, HostOrderResponse>
{
    public async Task<Result<HostOrderResponse>> Handle(GetHostOrderQuery request, CancellationToken cancellationToken)
    {
        HostOrderResponse? item = await host.GetOrderAsync(request.Id, cancellationToken);
        return item is null
            ? Result.Failure<HostOrderResponse>(MarketingIntelErrors.NotFound)
            : item;
    }
}
