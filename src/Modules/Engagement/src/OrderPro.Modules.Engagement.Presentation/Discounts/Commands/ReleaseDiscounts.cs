using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.ReserveDiscounts;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.TransitionDiscountReservation;

namespace OrderPro.Modules.Engagement.Presentation.Discounts;

internal sealed class ReleaseDiscounts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("engagement/discounts/release", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<DiscountReservationResponse> result = await sender.Send(
                new TransitionDiscountReservationCommand(request.ReservationId, request.IdempotencyKey, false),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerCartsWrite)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Discounts);
    }

    internal sealed class Request
    {
        public Guid ReservationId { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
