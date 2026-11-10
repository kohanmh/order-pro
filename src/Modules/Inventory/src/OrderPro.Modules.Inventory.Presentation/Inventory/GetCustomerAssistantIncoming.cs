using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Inventory.Application.Assistant.Queries.GetAssistantProductAvailability;

namespace OrderPro.Modules.Inventory.Presentation.Inventory;

internal sealed class GetCustomerAssistantIncoming : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/assistant/customer/incoming", async (
            Guid? productId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<AssistantIncomingResponse> result = await sender.Send(
                new GetAssistantIncomingQuery(productId),
                cancellationToken);
            return result.Match(
                value => Results.Ok(new
                {
                    items = value.Items.Select(item => new
                    {
                        item.ProductId,
                        item.Quantity,
                        item.ExpectedAtUtc
                    }),
                    value.AsOfUtc
                }),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerAvailabilityRead)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);
    }
}
