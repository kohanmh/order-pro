using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Inventory.Application.Movements.Queries.GetStockMovements;

namespace OrderPro.Modules.Inventory.Presentation.Inventory;

internal sealed class GetStockMovements : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/admin/movements", async (
            Guid? stockId,
            int? limit,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<StockMovementResponse>> result =
                await sender.Send(new GetStockMovementsQuery(stockId, limit), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<IReadOnlyList<StockMovementResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Movements);
    }
}
