using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Shipments;
using OrderPro.Modules.Ordering.Application.Shipments.Commands.CreateShipment;

namespace OrderPro.Modules.Ordering.Presentation.Shipments;

internal sealed class CreateShipment : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("ordering/admin/shipments/", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetTrustedId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            var command = new CreateShipmentCommand(
                actorId,
                request.ShipmentNumber,
                request.OrderId,
                request.RouteStopId,
                request.WarehouseId,
                request.WarehouseCode,
                (request.Items ?? []).Select(item => new CreateShipmentItem(
                    item.OrderLineId,
                    item.SubstitutionId,
                    item.Quantity,
                    (item.Allocations ?? []).Select(allocation => new CreateShipmentAllocation(
                        allocation.ReservationId,
                        allocation.Quantity,
                        allocation.LotNumber,
                        allocation.ExpiresAt,
                        allocation.UnitCostMinorUnits)).ToArray())).ToArray(),
                request.IdempotencyKey);

            Result<ShipmentResponse> result = await sender.Send(command, cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageShipments)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Shipments);
    }

    internal sealed class Request
    {
        public string ShipmentNumber { get; init; } = string.Empty;
        public Guid OrderId { get; init; }
        public Guid? RouteStopId { get; init; }
        public Guid WarehouseId { get; init; }
        public string WarehouseCode { get; init; } = string.Empty;
        public IReadOnlyList<Item>? Items { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }

    internal sealed class Item
    {
        public Guid OrderLineId { get; init; }
        public Guid? SubstitutionId { get; init; }
        public int Quantity { get; init; }
        public IReadOnlyList<Allocation>? Allocations { get; init; }
    }

    internal sealed class Allocation
    {
        public Guid ReservationId { get; init; }
        public decimal Quantity { get; init; }
        public string LotNumber { get; init; } = string.Empty;
        public DateOnly? ExpiresAt { get; init; }
        public long UnitCostMinorUnits { get; init; }
    }
}
