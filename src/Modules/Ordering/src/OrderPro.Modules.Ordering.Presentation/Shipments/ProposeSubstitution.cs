using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Shipments;
using OrderPro.Modules.Ordering.Application.Shipments.Commands.ProposeSubstitution;

namespace OrderPro.Modules.Ordering.Presentation.Shipments;

internal sealed class ProposeSubstitution : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("ordering/admin/shipments/substitutions", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetTrustedId(claims, out _))
            {
                return Results.Unauthorized();
            }

            var command = new ProposeSubstitutionCommand(
                request.OrderLineId,
                request.SubstituteProductId,
                request.Quantity,
                request.UnitPriceMinorUnits,
                request.Reason,
                request.IdempotencyKey);

            Result<ProductSubstitutionResponse> result = await sender.Send(command, cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageShipments)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Shipments);
    }

    internal sealed class Request
    {
        public Guid OrderLineId { get; init; }
        public Guid SubstituteProductId { get; init; }
        public int Quantity { get; init; }
        public long UnitPriceMinorUnits { get; init; }
        public string Reason { get; init; } = string.Empty;
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
