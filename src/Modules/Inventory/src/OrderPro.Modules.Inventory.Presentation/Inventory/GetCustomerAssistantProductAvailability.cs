using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Inventory.Application.Assistant.Queries.GetAssistantProductAvailability;

namespace OrderPro.Modules.Inventory.Presentation.Inventory;

internal sealed class GetCustomerAssistantProductAvailability : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/assistant/customer/products/{productId:guid}/availability", async (
            Guid productId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<AssistantAvailabilityResponse> result = await sender.Send(
                new GetAssistantProductAvailabilityQuery(productId),
                cancellationToken);
            return result.Match(
                value => Results.Ok(new
                {
                    value.ProductId,
                    inStock = value.Available > 0,
                    available = Math.Max(0, value.Available)
                }),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerAvailabilityRead)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);
    }
}
