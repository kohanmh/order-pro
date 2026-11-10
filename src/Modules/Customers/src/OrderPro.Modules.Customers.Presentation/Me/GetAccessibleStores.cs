using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleStores;
using OrderPro.BuildingBlocks.Application.Authentication;

namespace OrderPro.Modules.Customers.Presentation.Me;

internal sealed class GetAccessibleStores : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("me/customers/{customerId:guid}/stores", async (
            Guid customerId,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId))
            {
                return Results.Unauthorized();
            }

            Guid? delegatedStoreId = VisitorStoreSessionContract.TryRead(claims, out VisitorStoreSession scope)
                && scope.CustomerId == customerId
                    ? scope.StoreId
                    : null;
            Result<IReadOnlyList<AccessibleStoreResponse>> result =
                await sender.Send(
                    new GetAccessibleStoresQuery(userId, customerId, delegatedStoreId),
                    cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerProfileRead)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Me);
    }
}
