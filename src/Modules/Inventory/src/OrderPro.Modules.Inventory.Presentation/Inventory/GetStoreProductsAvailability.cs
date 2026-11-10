using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductsAvailability;

namespace OrderPro.Modules.Inventory.Presentation.Inventory;

internal sealed class GetStoreProductsAvailability : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/products/availability", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<StoreProductAvailabilityResponse>> result =
                await sender.Send(
                    new GetStoreProductsAvailabilityQuery(
                        request.StoreId,
                        request.ProductIds ?? [],
                        request.VendorBranchId),
                    cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        // Batch storefront availability for Catalog/Ordering with Customer tokens (not admin stock UI).
        .RequireAuthorization(Permissions.CustomerAvailabilityRead)
        .Produces<Result<IReadOnlyList<StoreProductAvailabilityResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Stocks);
    }

    internal sealed class Request
    {
        public Guid StoreId { get; init; }

        public IReadOnlyList<Guid>? ProductIds { get; init; }

        public Guid? VendorBranchId { get; init; }
    }
}
