using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Inventory.Application.Assistant.Queries.GetAssistantProductAvailability;

namespace OrderPro.Modules.Inventory.Presentation.Inventory;

internal sealed class GetAssistantIncoming : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/assistant/incoming", async (
            Guid? productId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<AssistantIncomingResponse> result =
                await sender.Send(new GetAssistantIncomingQuery(productId), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetWarehouses)
        .Produces<Result<AssistantIncomingResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);
    }
}
