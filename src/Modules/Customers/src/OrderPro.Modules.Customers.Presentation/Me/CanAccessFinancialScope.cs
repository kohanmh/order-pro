using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Customers.Application.Customers.Queries.CanAccessFinancialScope;

namespace OrderPro.Modules.Customers.Presentation.Me;

internal sealed class CanAccessFinancialScope : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("me/customers/{customerId:guid}/financial-access", async (
            Guid customerId,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId))
            {
                return Results.Unauthorized();
            }

            Result<bool> result =
                await sender.Send(new CanAccessFinancialScopeQuery(userId, customerId), cancellationToken);

            if (result.IsFailure)
            {
                return ApiResults.Problem(result);
            }

            return result.Value ? Results.NoContent() : Results.NotFound();
        })
        .RequireAuthorization(Permissions.CustomerProfileRead)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Me);
    }
}
