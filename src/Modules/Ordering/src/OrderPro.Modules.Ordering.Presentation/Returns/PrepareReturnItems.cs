using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Returns;
using OrderPro.Modules.Ordering.Application.Returns.Commands.PrepareReturnItems;

namespace OrderPro.Modules.Ordering.Presentation.Returns;

internal sealed class PrepareReturnItems : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("ordering/admin/returns/{returnId:guid}/items", async (
            Guid returnId,
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetTrustedId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            var command = new PrepareReturnItemsCommand(
                actorId,
                returnId,
                (request.Items ?? []).Select(x => new PrepareReturnItem(
                    x.OrderLineId,
                    x.Quantity,
                    x.Condition,
                    x.Resolution,
                    x.LotNumber,
                    x.Notes)).ToArray(),
                request.IdempotencyKey);

            Result<PrepareReturnItemsResponse> result = await sender.Send(command, cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageReturns)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Returns);
    }

    internal sealed class Request
    {
        public IReadOnlyList<Item>? Items { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }

    internal sealed class Item
    {
        public Guid OrderLineId { get; init; }
        public int Quantity { get; init; }
        public string Condition { get; init; } = string.Empty;
        public string Resolution { get; init; } = string.Empty;
        public string LotNumber { get; init; } = string.Empty;
        public string Notes { get; init; } = string.Empty;
    }
}
