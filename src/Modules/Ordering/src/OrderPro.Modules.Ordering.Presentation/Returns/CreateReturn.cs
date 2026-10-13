using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Returns;
using OrderPro.Modules.Ordering.Application.Returns.Commands.CreateReturn;

namespace OrderPro.Modules.Ordering.Presentation.Returns;

internal sealed class CreateReturn : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("returns", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            var command = new CreateReturnCommand(
                actorId,
                request.OrderId,
                (request.Lines ?? []).Select(x => new CreateReturnLine(
                    x.OrderLineId,
                    x.Quantity,
                    x.Reason,
                    x.Resolution)).ToArray(),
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
        public Guid OrderId { get; init; }
        public IReadOnlyList<Line>? Lines { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }

    internal sealed class Line
    {
        public Guid OrderLineId { get; init; }
        public int Quantity { get; init; }
        public string Reason { get; init; } = string.Empty;
        public string Resolution { get; init; } = "credit";
    }
}
