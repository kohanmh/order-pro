using System.Security.Claims;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Inventory.Application.Transfers;

namespace OrderPro.Modules.Inventory.Presentation.Transfers;

internal sealed class GetStockTransfers : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/admin/transfers", async (
            int page,
            int pageSize,
            string? status,
            Guid? warehouseId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<StockTransferResponse>> result =
                await sender.Send(new GetStockTransfersQuery(page, pageSize, status, warehouseId), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetWarehouses)
        .Produces<Result<PaginatedResult<StockTransferResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Transfers);
    }
}

internal sealed class GetStockTransfer : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/admin/transfers/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<StockTransferDetailResponse> result =
                await sender.Send(new GetStockTransferQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetWarehouses)
        .Produces<Result<StockTransferDetailResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Transfers);
    }
}

internal sealed class CreateStockTransfer : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/transfers", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            Result<StockTransferResponse> result = await sender.Send(
                new CreateStockTransferCommand(
                    actorId,
                    request.TransferNumber,
                    request.SourceWarehouseId,
                    request.DestinationWarehouseId,
                    request.Lines ?? [],
                    request.IdempotencyKey),
                cancellationToken);
            return result.Match(
                transfer => Results.Created($"/inventory/admin/transfers/{transfer.Id}", transfer),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Transfers);
    }

    internal sealed class Request
    {
        public string TransferNumber { get; init; } = string.Empty;
        public Guid SourceWarehouseId { get; init; }
        public Guid DestinationWarehouseId { get; init; }
        public IReadOnlyList<StockTransferLineRequest>? Lines { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}

internal sealed class DispatchStockTransfer : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/transfers/{id:guid}/dispatch", async (
            Guid id,
            DocumentRequest request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<StockTransferResponse> result = await sender.Send(
                new DispatchStockTransferCommand(id, request.RowVersion, request.IdempotencyKey),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Transfers);
    }
}

internal sealed class ReceiveStockTransfer : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/transfers/{id:guid}/receive", async (
            Guid id,
            DocumentRequest request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<StockTransferResponse> result = await sender.Send(
                new ReceiveStockTransferCommand(id, request.RowVersion, request.IdempotencyKey),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Transfers);
    }
}

internal sealed class DocumentRequest
{
    public string RowVersion { get; init; } = string.Empty;
    public string IdempotencyKey { get; init; } = string.Empty;
}
