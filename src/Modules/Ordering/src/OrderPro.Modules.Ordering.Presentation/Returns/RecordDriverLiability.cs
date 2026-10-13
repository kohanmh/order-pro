using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Returns;
using OrderPro.Modules.Ordering.Application.Returns.Commands.RecordDriverLiability;

namespace OrderPro.Modules.Ordering.Presentation.Returns;

internal sealed class RecordDriverLiability : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("ordering/admin/returns/driver-liabilities", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetTrustedId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            var command = new RecordDriverLiabilityCommand(
                actorId,
                request.DriverId,
                request.RouteId,
                request.OrderLineId,
                request.ProductId,
                request.Quantity,
                request.UnitPriceMinorUnits,
                request.Reason,
                request.Note,
                request.IdempotencyKey);

            Result<DriverLiabilityResponse> result = await sender.Send(command, cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageReturns)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Returns);
    }

    internal sealed class Request
    {
        public Guid DriverId { get; init; }
        public Guid RouteId { get; init; }
        public Guid OrderLineId { get; init; }
        public Guid ProductId { get; init; }
        public int Quantity { get; init; }
        public long UnitPriceMinorUnits { get; init; }
        public string Reason { get; init; } = string.Empty;
        public string Note { get; init; } = string.Empty;
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
