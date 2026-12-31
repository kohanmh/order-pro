using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Credits;
using OrderPro.Modules.Finance.Application.Credits.Commands.ReserveCredit;

namespace OrderPro.Modules.Finance.Presentation.Credits;

internal sealed class PostReserveCredit : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("finance/credit-reservations", async (
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<CreditOperationResponse> result = await sender.Send(
                new ReserveCreditCommand(
                    body.CustomerId,
                    body.OrderId,
                    body.AmountMinorUnits,
                    body.IdempotencyKey),
                cancellationToken);
            return result.Match(FinanceHttp.Created, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CreditsWrite)
        .Produces<Result<CreditOperationResponse>>(StatusCodes.Status201Created, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Credits);
    }

    internal sealed record Request(
        Guid CustomerId,
        Guid OrderId,
        long AmountMinorUnits,
        string IdempotencyKey);
}
