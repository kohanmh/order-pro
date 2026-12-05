using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Identity;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Queries.GetDeliveryRoute;

internal sealed class GetDeliveryRouteQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IVendorBranchLookupClient vendorBranches,
    IUserDirectoryClient users)
    : IQueryHandler<GetDeliveryRouteQuery, DeliveryRouteResponse>
{
    public async Task<Result<DeliveryRouteResponse>> Handle(
        GetDeliveryRouteQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        Result<DeliveryRouteResponse> loaded = await RoutingQueries.LoadRouteAsync(connection, request.Id, false, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded;
        }

        return await RoutingMaps.WithPartyNamesAsync(
            loaded.Value,
            vendorBranches,
            users,
            request.AccessToken,
            cancellationToken);
    }
}
