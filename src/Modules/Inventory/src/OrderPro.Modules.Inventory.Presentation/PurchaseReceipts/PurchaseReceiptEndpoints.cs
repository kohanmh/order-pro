using System.Security.Claims;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Inventory.Application.PurchaseReceipts;

namespace OrderPro.Modules.Inventory.Presentation.PurchaseReceipts;

internal sealed class GetPurchaseReceipts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/admin/purchase-receipts", async (
            int page,
            int pageSize,
            string? status,
            Guid? warehouseId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<PurchaseReceiptResponse>> result =
                await sender.Send(new GetPurchaseReceiptsQuery(page, pageSize, status, warehouseId), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetWarehouses)
        .Produces<Result<PaginatedResult<PurchaseReceiptResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.PurchaseReceipts);
    }
}

internal sealed class GetPurchaseReceipt : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/admin/purchase-receipts/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PurchaseReceiptDetailResponse> result =
                await sender.Send(new GetPurchaseReceiptQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetWarehouses)
        .Produces<Result<PurchaseReceiptDetailResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.PurchaseReceipts);
    }
}

internal sealed class CreatePurchaseReceipt : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/purchase-receipts", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            Result<PurchaseReceiptResponse> result = await sender.Send(
                new CreatePurchaseReceiptCommand(
                    actorId,
                    request.ReceiptNumber,
                    request.WarehouseId,
                    request.VendorBranchId,
                    request.SupplierDocumentNumber,
                    request.ReceivedAtUtc,
                    request.Lines ?? [],
                    request.IdempotencyKey),
                cancellationToken);
            return result.Match(
                receipt => Results.Created($"/inventory/admin/purchase-receipts/{receipt.Id}", receipt),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.PurchaseReceipts);
    }

    internal sealed class Request
    {
        public string ReceiptNumber { get; init; } = string.Empty;
        public Guid WarehouseId { get; init; }
        public Guid VendorBranchId { get; init; }
        public string SupplierDocumentNumber { get; init; } = string.Empty;
        public DateTime ReceivedAtUtc { get; init; }
        public IReadOnlyList<PurchaseReceiptLineRequest>? Lines { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}

internal sealed class PostPurchaseReceipt : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/purchase-receipts/{id:guid}/post", async (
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

            Result<PurchaseReceiptResponse> result = await sender.Send(
                new PostPurchaseReceiptCommand(actorId, id, request.RowVersion, request.IdempotencyKey),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.PurchaseReceipts);
    }

    internal sealed class Request
    {
        public string RowVersion { get; init; } = string.Empty;
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
