using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts;

internal sealed class GetHostProductQueryHandler(IHostDirectory host)
    : IQueryHandler<GetHostProductQuery, HostProductResponse>
{
    public async Task<Result<HostProductResponse>> Handle(GetHostProductQuery request, CancellationToken cancellationToken)
    {
        HostProductResponse? item = await host.GetProductAsync(request.Id, cancellationToken);
        return item is null
            ? Result.Failure<HostProductResponse>(MarketingIntelErrors.NotFound)
            : item;
    }
}
