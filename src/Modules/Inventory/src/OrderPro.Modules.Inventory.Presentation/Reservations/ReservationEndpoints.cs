using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Inventory.Application.Reservations.Commands.ReserveStock;
using OrderPro.Modules.Inventory.Application.Reservations.Commands.TransitionOrderItem;
using OrderPro.Modules.Inventory.Application.Reservations.Commands.TransitionReservation;
using OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservations;
using OrderPro.Modules.Inventory.Application.Stocks;
using OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservation;

namespace OrderPro.Modules.Inventory.Presentation.Reservations;

internal sealed class GetReservations : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/admin/reservations", async (
            int page,
            int pageSize,
            string? status,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<ReservationAdminResponse>> result =
                await sender.Send(new GetReservationsQuery(page, pageSize, status), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetWarehouses)
        .Produces<Result<PaginatedResult<ReservationAdminResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Reservations);
    }
}

internal sealed class GetReservation : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/admin/reservations/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<ReservationAdminResponse> result = await sender.Send(new GetReservationQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetWarehouses)
        .Produces<Result<ReservationAdminResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Reservations);
    }
}

internal sealed class ReserveStock : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/reservations", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<StockReservationResponse> result = await sender.Send(
                new ReserveStockCommand(
                    request.ProductId,
                    request.WarehouseId,
                    request.OrderItemId,
                    request.Quantity,
                    request.ExpiresAtUtc,
                    request.IdempotencyKey,
                    request.CorrelationId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Reservations);
    }

    internal sealed class Request
    {
        public Guid ProductId { get; init; }
        public Guid WarehouseId { get; init; }
        public Guid OrderItemId { get; init; }
        public decimal Quantity { get; init; }
        public DateTime ExpiresAtUtc { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
        public Guid CorrelationId { get; init; }
    }
}

internal sealed class CommitReservation : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/reservations/{id:guid}/commit", async (
            Guid id,
            TransitionRequest request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<InventoryOperationResponse> result = await sender.Send(
                new CommitReservationCommand(id, request.IdempotencyKey, request.CorrelationId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Reservations);
    }
}

internal sealed class ReleaseReservation : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/reservations/{id:guid}/release", async (
            Guid id,
            TransitionRequest request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<InventoryOperationResponse> result = await sender.Send(
                new ReleaseReservationCommand(id, request.IdempotencyKey, request.CorrelationId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Reservations);
    }
}

internal sealed class ExpireReservation : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/reservations/{id:guid}/expire", async (
            Guid id,
            TransitionRequest request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<InventoryOperationResponse> result = await sender.Send(
                new ExpireReservationCommand(id, request.IdempotencyKey, request.CorrelationId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Reservations);
    }
}

internal sealed class CommitOrderItemReservations : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/order-items/{id:guid}/commit", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<int> result = await sender.Send(new CommitOrderItemReservationsCommand(id), cancellationToken);
            return result.Match(count => Results.Ok(new { Count = count }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Reservations);
    }
}

internal sealed class ReleaseOrderItemReservations : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/order-items/{id:guid}/release", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<int> result = await sender.Send(new ReleaseOrderItemReservationsCommand(id), cancellationToken);
            return result.Match(count => Results.Ok(new { Count = count }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Reservations);
    }
}

internal sealed class ReverseCommittedOrderItem : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/order-items/{id:guid}/reverse-commit", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new ReverseCommittedOrderItemCommand(id), cancellationToken);
            return result.Match(() => Results.Ok(new { Id = id }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Reservations);
    }
}

internal sealed class TransitionRequest
{
    public string IdempotencyKey { get; init; } = string.Empty;
    public Guid CorrelationId { get; init; }
}
