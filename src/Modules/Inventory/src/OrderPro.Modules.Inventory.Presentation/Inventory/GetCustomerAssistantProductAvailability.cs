using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;

namespace OrderPro.Modules.Inventory.Presentation.Inventory;

internal sealed class GetCustomerAssistantProductAvailability : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/assistant/customer/products/{productId:guid}/availability", async (
            Guid productId,
            Guid storeId,
            Guid? vendorBranchId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (storeId == Guid.Empty)
            {
                return Results.BadRequest(new { title = "storeId is required" });
            }

            Result<StoreProductAvailabilityResponse> result = await sender.Send(
                new GetStoreProductAvailabilityQuery(productId, storeId, vendorBranchId),
                cancellationToken);
            return result.Match(
                value => Results.Ok(new
                {
                    value.ProductId,
                    value.StoreId,
                    vendorBranchId,
                    inStock = value.Available > 0,
                    available = Math.Max(0, value.Available),
                    value.WarehouseCount
                }),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerAvailabilityRead)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);
    }
}
