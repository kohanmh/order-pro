using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts;

internal sealed class GetHostOrderEconomicsQueryHandler(IHostDirectory host)
    : IQueryHandler<GetHostOrderEconomicsQuery, HostOrderEconomicsResponse>
{
    public async Task<Result<HostOrderEconomicsResponse>> Handle(
        GetHostOrderEconomicsQuery request,
        CancellationToken cancellationToken)
    {
        HostOrderEconomicsResponse? item = await host.GetOrderEconomicsAsync(request.Id, cancellationToken);
        return item is null
            ? Result.Failure<HostOrderEconomicsResponse>(MarketingIntelErrors.NotFound)
            : item;
    }
}
