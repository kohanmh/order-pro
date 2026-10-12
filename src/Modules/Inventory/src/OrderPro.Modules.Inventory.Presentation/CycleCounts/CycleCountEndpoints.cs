using System.Security.Claims;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Inventory.Application.CycleCounts;

namespace OrderPro.Modules.Inventory.Presentation.CycleCounts;

internal sealed class GetCycleCounts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/admin/cycle-counts", async (
            int page,
            int pageSize,
            string? status,
            Guid? warehouseId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<CycleCountResponse>> result =
                await sender.Send(new GetCycleCountsQuery(page, pageSize, status, warehouseId), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetWarehouses)
        .Produces<Result<PaginatedResult<CycleCountResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.CycleCounts);
    }
}

internal sealed class GetCycleCount : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/admin/cycle-counts/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<CycleCountDetailResponse> result =
                await sender.Send(new GetCycleCountQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetWarehouses)
        .Produces<Result<CycleCountDetailResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.CycleCounts);
    }
}

internal sealed class CreateCycleCount : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/cycle-counts", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            Result<CycleCountResponse> result = await sender.Send(
                new CreateCycleCountCommand(
                    actorId,
                    request.CountNumber,
                    request.WarehouseId,
                    request.CountedAtUtc,
                    request.Lines ?? [],
                    request.IdempotencyKey),
                cancellationToken);
            return result.Match(
                count => Results.Created($"/inventory/admin/cycle-counts/{count.Id}", count),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.CycleCounts);
    }

    internal sealed class Request
    {
        public string CountNumber { get; init; } = string.Empty;
        public Guid WarehouseId { get; init; }
        public DateTime CountedAtUtc { get; init; }
        public IReadOnlyList<CycleCountLineRequest>? Lines { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}

internal sealed class PostCycleCount : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/cycle-counts/{id:guid}/post", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<CycleCountResponse> result = await sender.Send(
                new PostCycleCountCommand(id, request.RowVersion, request.IdempotencyKey),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.CycleCounts);
    }

    internal sealed class Request
    {
        public string RowVersion { get; init; } = string.Empty;
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
