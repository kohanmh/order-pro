using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Credits;
using OrderPro.Modules.Finance.Application.Credits.Commands.ReleaseCredit;

namespace OrderPro.Modules.Finance.Presentation.Credits;

internal sealed class PostReleaseCreditReservation : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("finance/credit-reservations/{reservationId:guid}/release", async (
            Guid reservationId,
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<CreditOperationResponse> result = await sender.Send(
                new ReleaseCreditCommand(reservationId, body.IdempotencyKey),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CreditsWrite)
        .Produces<Result<CreditOperationResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Credits);
    }

    internal sealed record Request(string IdempotencyKey);
}
