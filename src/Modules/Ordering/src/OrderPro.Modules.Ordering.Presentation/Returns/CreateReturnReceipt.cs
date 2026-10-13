using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Returns;
using OrderPro.Modules.Ordering.Application.Returns.Commands.CreateReturnReceipt;

namespace OrderPro.Modules.Ordering.Presentation.Returns;

internal sealed class CreateReturnReceipt : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("ordering/admin/returns/{returnId:guid}/receipts", async (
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

            var command = new CreateReturnReceiptCommand(
                actorId,
                returnId,
                request.ReceiptNumber,
                request.WarehouseId,
                (request.Lines ?? []).Select(x => new CreateReturnReceiptLine(
                    x.ReturnItemId,
                    x.Quantity,
                    x.InspectedCondition,
                    x.OriginalLotId,
                    x.ReceivedLotId,
                    x.Notes)).ToArray(),
                request.IdempotencyKey);

            Result<ReturnReceiptResponse> result = await sender.Send(command, cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageReturns)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Returns);
    }

    internal sealed class Request
    {
        public string ReceiptNumber { get; init; } = string.Empty;
        public Guid WarehouseId { get; init; }
        public IReadOnlyList<Line>? Lines { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }

    internal sealed class Line
    {
        public Guid ReturnItemId { get; init; }
        public int Quantity { get; init; }
        public string InspectedCondition { get; init; } = string.Empty;
        public Guid OriginalLotId { get; init; }
        public Guid ReceivedLotId { get; init; }
        public string Notes { get; init; } = string.Empty;
    }
}
