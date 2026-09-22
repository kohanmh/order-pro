using OrderPro.BuildingBlocks.Application.Pagination;
using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Inventory.Application.Lots;

namespace OrderPro.Modules.Inventory.Presentation.Lots;

internal sealed class GetLots : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/admin/lots", async (
            int page,
            int pageSize,
            Guid? warehouseId,
            Guid? productId,
            string? status,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<InventoryLotResponse>> result =
                await sender.Send(new GetLotsQuery(page, pageSize, warehouseId, productId, status), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<PaginatedResult<InventoryLotResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Lots);
    }
}

internal sealed class GetLot : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/admin/lots/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<InventoryLotResponse> result = await sender.Send(new GetLotQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<InventoryLotResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Lots);
    }
}

internal sealed class CreateLot : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/lots", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            Result<InventoryLotResponse> result = await sender.Send(
                new CreateLotCommand(
                    actorId,
                    request.ProductId,
                    request.WarehouseId,
                    request.LotNumber,
                    request.ManufacturedAt,
                    request.ExpiresAt,
                    request.OpeningQuantity,
                    request.UnitCost,
                    request.SupplierReference,
                    request.IdempotencyKey),
                cancellationToken);
            return result.Match(
                lot => Results.Created($"/inventory/admin/lots/{lot.Id}", lot),
                ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Lots);
    }

    internal sealed class Request
    {
        public Guid ProductId { get; init; }
        public Guid WarehouseId { get; init; }
        public string LotNumber { get; init; } = string.Empty;
        public DateOnly? ManufacturedAt { get; init; }
        public DateOnly? ExpiresAt { get; init; }
        public decimal OpeningQuantity { get; init; }
        public decimal UnitCost { get; init; }
        public string SupplierReference { get; init; } = string.Empty;
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}

internal sealed class SetLotQuality : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/lots/{id:guid}/quality", async (
            Guid id,
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            Result<InventoryLotResponse> result = await sender.Send(
                new SetLotQualityCommand(
                    actorId, id, request.Status, request.Reason, request.RowVersion, request.IdempotencyKey),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Lots);
    }

    internal sealed class Request
    {
        public string Status { get; init; } = string.Empty;
        public string Reason { get; init; } = string.Empty;
        public string RowVersion { get; init; } = string.Empty;
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}

internal sealed class ReleaseReturnLot : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/lots/{id:guid}/release-return", async (
            Guid id,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            Result result = await sender.Send(new ReleaseReturnLotCommand(actorId, id), cancellationToken);
            return result.Match(() => Results.Ok(new { Id = id }), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Lots);
    }
}
