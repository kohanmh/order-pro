using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Credits;
using OrderPro.Modules.Finance.Application.Credits.Commands.AdjustCustomerCredit;

namespace OrderPro.Modules.Finance.Presentation.Credits;

internal sealed class PostAdminAdjustCustomerCredit : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("finance/admin/credit-accounts/adjust", async (
            Request body,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.IsFinanceAdmin(claims))
            {
                return Results.Forbid();
            }

            Result<CreditOperationResponse> result = await sender.Send(
                new AdjustCustomerCreditCommand(
                    body.CustomerId,
                    body.TargetCommittedMinorUnits,
                    body.Description,
                    body.IdempotencyKey),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<CreditOperationResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Credits);
    }

    internal sealed record Request(
        Guid CustomerId,
        long TargetCommittedMinorUnits,
        string Description,
        string IdempotencyKey);
}
