using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Inventory.Application.Warehouses.Commands.CreateWarehouse;
using OrderPro.Modules.Inventory.Application.Warehouses.Queries.GetWarehouses;

namespace OrderPro.Modules.Inventory.Presentation.Warehouses;

internal sealed class CreateWarehouse : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/warehouses", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<WarehouseResponse> result = await sender.Send(
                new CreateWarehouseCommand(request.Name, request.Code, request.VendorBranchId),
                cancellationToken);
            return result.Match(
                warehouse => Results.Created($"/inventory/admin/warehouses/{warehouse.Id}", warehouse),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Warehouses);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public string Code { get; init; } = string.Empty;
        public Guid? VendorBranchId { get; init; }
    }
}
