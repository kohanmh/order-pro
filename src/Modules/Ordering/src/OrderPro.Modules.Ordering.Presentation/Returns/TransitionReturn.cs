using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Returns;
using OrderPro.Modules.Ordering.Application.Returns.Commands.TransitionReturn;

namespace OrderPro.Modules.Ordering.Presentation.Returns;

internal sealed class TransitionReturn : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("returns/transition", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            var command = new TransitionReturnCommand(
                actorId,
                request.ReturnId,
                request.Action,
                request.RowVersion,
                request.IdempotencyKey);

            Result<ReturnStateResponse> result = await sender.Send(command, cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageReturns)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Returns);
    }

    internal sealed class Request
    {
        public Guid ReturnId { get; init; }
        public string Action { get; init; } = string.Empty;
        public string RowVersion { get; init; } = string.Empty;
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
