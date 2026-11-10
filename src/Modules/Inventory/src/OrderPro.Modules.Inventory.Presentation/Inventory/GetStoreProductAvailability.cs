using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;

namespace OrderPro.Modules.Inventory.Presentation.Inventory;

internal sealed class GetStoreProductAvailability : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/products/{productId:guid}/availability", async (
            Guid productId,
            Guid storeId,
            Guid? vendorBranchId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<StoreProductAvailabilityResponse> result =
                await sender.Send(
                    new GetStoreProductAvailabilityQuery(productId, storeId, vendorBranchId),
                    cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        // Storefront/cross-module read used by Ordering cart + Catalog homepage with Customer tokens.
        // Admin warehouse CRUD stays on inventory/admin/* with warehouses:read.
        .RequireAuthorization(Permissions.CustomerAvailabilityRead)
        .Produces<Result<StoreProductAvailabilityResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Stocks);
    }
}
