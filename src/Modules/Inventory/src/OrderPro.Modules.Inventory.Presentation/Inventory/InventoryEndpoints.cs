using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Inventory.Application.Assistant.Queries.GetAssistantProductAvailability;
using OrderPro.Modules.Inventory.Application.Inventory.Queries.GetServiceCapabilities;
using OrderPro.Modules.Inventory.Application.Maintenance;
using OrderPro.Modules.Inventory.Application.Movements.Queries.GetStockMovements;
using OrderPro.Modules.Inventory.Application.RouteReturns.Commands.ApplyRouteReturn;

namespace OrderPro.Modules.Inventory.Presentation.Inventory;

internal sealed class GetServiceCapabilities : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/capabilities", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<ServiceCapabilityResponse> result =
                await sender.Send(new GetServiceCapabilitiesQuery(), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<ServiceCapabilityResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Inventory);
    }
}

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

internal sealed class GetInventoryDiscrepancies : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/admin/maintenance/discrepancies", async (
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<InventoryDiscrepancyResponse>> result =
                await sender.Send(new GetInventoryDiscrepanciesQuery(), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<IReadOnlyList<InventoryDiscrepancyResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Maintenance);
    }
}

internal sealed class ExpireReservationsMaintenance : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/maintenance/expire-reservations", async (
            bool? apply,
            int? limit,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<MaintenanceCountResponse> result = await sender.Send(
                new ExpireReservationsMaintenanceCommand(apply == true, limit),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Maintenance);
    }
}

internal sealed class QuarantineExpiredLots : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/maintenance/quarantine-expired-lots", async (
            bool? apply,
            int? limit,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<MaintenanceCountResponse> result = await sender.Send(
                new QuarantineExpiredLotsCommand(apply == true, limit),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Maintenance);
    }
}

internal sealed class ApplyRouteReturn : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/route-returns", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            Result<RouteReturnReceiptResponse> result = await sender.Send(
                new ApplyRouteReturnCommand(
                    actorId,
                    request.RouteId,
                    request.ShipmentItemId,
                    request.ReservationId,
                    request.LotNumberSnapshot,
                    request.SellableQuantity,
                    request.DamagedQuantity,
                    request.IdempotencyKey),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.RouteReturns);
    }

    internal sealed class Request
    {
        public Guid RouteId { get; init; }
        public Guid ShipmentItemId { get; init; }
        public Guid ReservationId { get; init; }
        public string LotNumberSnapshot { get; init; } = string.Empty;
        public decimal SellableQuantity { get; init; }
        public decimal DamagedQuantity { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}

internal sealed class GetAssistantProductAvailability : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("inventory/assistant/products/{productId:guid}/availability", async (
            Guid productId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<AssistantAvailabilityResponse> result =
                await sender.Send(new GetAssistantProductAvailabilityQuery(productId), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<AssistantAvailabilityResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);
    }
}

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
        .RequireAuthorization()
        .Produces<Result<AssistantIncomingResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);
    }
}
