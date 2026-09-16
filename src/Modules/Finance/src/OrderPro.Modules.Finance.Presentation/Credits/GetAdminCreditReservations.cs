using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;
using OrderPro.Modules.Finance.Application.Credits;
using OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditReservations;

namespace OrderPro.Modules.Finance.Presentation.Credits;

internal sealed class GetAdminCreditReservations : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("finance/admin/credit-reservations", async (
            Guid? accountId,
            string? status,
            string? cursor,
            int? limit,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.IsFinanceAdmin(claims))
            {
                return Results.Forbid();
            }

            Result<FinancePageResponse<CreditReservationResponse>> result = await sender.Send(
                new GetCreditReservationsQuery(accountId, status, cursor, limit),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<FinancePageResponse<CreditReservationResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Credits);
    }
}
