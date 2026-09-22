using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Inventory.Application.Warehouses.Commands.ArchiveWarehouse;
using OrderPro.Modules.Inventory.Application.Warehouses.Commands.CreateWarehouse;
using OrderPro.Modules.Inventory.Application.Warehouses.Commands.UpdateWarehouse;
using OrderPro.Modules.Inventory.Application.Warehouses.Queries.GetWarehouse;
using OrderPro.Modules.Inventory.Application.Warehouses.Queries.GetWarehouses;

namespace OrderPro.Modules.Inventory.Presentation.Warehouses;

internal sealed class GetWarehouses : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/admin/warehouses", async (
            int page,
            int pageSize,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<WarehouseResponse>> result =
                await sender.Send(new GetWarehousesQuery(page, pageSize, searchTerm ?? ""), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<PaginatedResult<WarehouseResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Warehouses);
    }
}

internal sealed class GetWarehouse : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/admin/warehouses/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<WarehouseResponse> result = await sender.Send(new GetWarehouseQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<WarehouseResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Warehouses);
    }
}

internal sealed class CreateWarehouse : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/warehouses", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<WarehouseResponse> result =
                await sender.Send(new CreateWarehouseCommand(request.Name, request.Code), cancellationToken);
            return result.Match(
                warehouse => Results.Created($"/inventory/admin/warehouses/{warehouse.Id}", warehouse),
                ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Warehouses);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public string Code { get; init; } = string.Empty;
    }
}

internal sealed class UpdateWarehouse : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("inventory/admin/warehouses/{id:guid}", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<WarehouseResponse> result =
                await sender.Send(new UpdateWarehouseCommand(id, request.Name, request.Code), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Warehouses);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public string Code { get; init; } = string.Empty;
    }
}

internal sealed class ArchiveWarehouse : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("inventory/admin/warehouses/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new ArchiveWarehouseCommand(id), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Warehouses);
    }
}
