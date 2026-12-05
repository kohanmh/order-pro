using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Identity;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Routing;

namespace OrderPro.Modules.Ordering.Application.Routing.Queries.GetDriverRoutes;

internal sealed class GetDriverRoutesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IVendorBranchLookupClient vendorBranches,
    IUserDirectoryClient users)
    : IQueryHandler<GetDriverRoutesQuery, IReadOnlyList<DeliveryRouteResponse>>
{
    public async Task<Result<IReadOnlyList<DeliveryRouteResponse>>> Handle(
        GetDriverRoutesQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        IReadOnlyList<DeliveryRouteResponse> routes = await RoutingQueries.LoadRoutesAsync(
            connection,
            null,
            request.DriverId,
            null,
            cancellationToken);
        return Result.Success(await RoutingMaps.WithPartyNamesAsync(
            routes,
            vendorBranches,
            users,
            request.AccessToken,
            cancellationToken));
    }
}
