using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.GetHostIdentities;

internal sealed class GetHostIdentityQueryHandler(IHostDirectory host)
    : IQueryHandler<GetHostIdentityQuery, HostIdentityResponse>
{
    public async Task<Result<HostIdentityResponse>> Handle(GetHostIdentityQuery request, CancellationToken cancellationToken)
    {
        HostIdentityResponse? item = await host.GetIdentityAsync(request.UserId, cancellationToken);
        return item is null
            ? Result.Failure<HostIdentityResponse>(MarketingIntelErrors.NotFound)
            : item;
    }
}
