using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Shipments;
using OrderPro.Modules.Ordering.Application.Shipments.Commands.DecideSubstitution;

namespace OrderPro.Modules.Ordering.Presentation.Shipments;

internal sealed class DecideSubstitution : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("ordering/admin/shipments/substitutions/{id:guid}/decide", async (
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

            var command = new DecideSubstitutionCommand(
                actorId,
                id,
                request.Accept,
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
        public bool Accept { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
