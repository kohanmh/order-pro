using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Inventory.Application.Movements.Queries.GetStockMovements;

namespace OrderPro.Modules.Inventory.Presentation.Inventory;

internal sealed class GetInventoryOperations : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/admin/operations", async (
            int? limit,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<InventoryOperationItemResponse>> result =
                await sender.Send(new GetInventoryOperationsQuery(limit), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<IReadOnlyList<InventoryOperationItemResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Operations);
    }
}
