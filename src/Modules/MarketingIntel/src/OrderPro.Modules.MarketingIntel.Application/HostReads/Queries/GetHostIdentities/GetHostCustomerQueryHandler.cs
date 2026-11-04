using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.GetHostIdentities;

internal sealed class GetHostCustomerQueryHandler(IHostDirectory host)
    : IQueryHandler<GetHostCustomerQuery, HostCustomerResponse>
{
    public async Task<Result<HostCustomerResponse>> Handle(GetHostCustomerQuery request, CancellationToken cancellationToken)
    {
        HostCustomerResponse? item = await host.GetCustomerAsync(request.Id, cancellationToken);
        return item is null
            ? Result.Failure<HostCustomerResponse>(MarketingIntelErrors.NotFound)
            : item;
    }
}
