using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Shipments;
using OrderPro.Modules.Ordering.Application.Shipments.Commands.TransitionShipment;

namespace OrderPro.Modules.Ordering.Presentation.Shipments;

internal sealed class TransitionShipment : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("ordering/admin/shipments/{id:guid}/transition", async (
            Guid id,
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetTrustedId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            var command = new TransitionShipmentCommand(
                actorId,
                id,
                request.Action,
                request.RowVersion,
                request.IdempotencyKey,
                request.Outcomes?.Select(x => new ShipmentOutcomeInput(
                    x.ShipmentItemId,
                    x.DeliveredQuantity,
                    x.ShortQuantity,
                    x.DamagedQuantity,
                    x.ExceptionDescription)).ToArray());

            Result<ShipmentResponse> result = await sender.Send(command, cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageShipments)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Shipments);
    }

    internal sealed class Request
    {
        public string Action { get; init; } = string.Empty;
        public string RowVersion { get; init; } = string.Empty;
        public string IdempotencyKey { get; init; } = string.Empty;
        public IReadOnlyList<Outcome>? Outcomes { get; init; }
    }

    internal sealed class Outcome
    {
        public Guid ShipmentItemId { get; init; }
        public int DeliveredQuantity { get; init; }
        public int ShortQuantity { get; init; }
        public int DamagedQuantity { get; init; }
        public string? ExceptionDescription { get; init; }
    }
}
