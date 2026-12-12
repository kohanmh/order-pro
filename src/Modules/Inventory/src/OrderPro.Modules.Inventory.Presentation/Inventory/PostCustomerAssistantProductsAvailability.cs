using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductsAvailability;

namespace OrderPro.Modules.Inventory.Presentation.Inventory;

internal sealed class PostCustomerAssistantProductsAvailability : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/assistant/customer/products/availability", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (request.StoreId == Guid.Empty)
            {
                return Results.BadRequest(new { title = "storeId is required" });
            }

            Result<IReadOnlyList<StoreProductAvailabilityResponse>> result = await sender.Send(
                new GetStoreProductsAvailabilityQuery(
                    request.StoreId,
                    request.ProductIds ?? [],
                    request.VendorBranchId),
                cancellationToken);

            return result.Match(
                values => Results.Ok(new
                {
                    storeId = request.StoreId,
                    vendorBranchId = request.VendorBranchId,
                    items = values.Select(value => new
                    {
                        value.ProductId,
                        value.StoreId,
                        inStock = value.Available > 0,
                        available = Math.Max(0, value.Available),
                        value.WarehouseCount
                    })
                }),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerAvailabilityRead)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);
    }

    internal sealed class Request
    {
        public Guid StoreId { get; init; }
        public IReadOnlyList<Guid>? ProductIds { get; init; }
        public Guid? VendorBranchId { get; init; }
    }
}
