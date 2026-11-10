using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetOrderableBranches;
using OrderPro.BuildingBlocks.Application.Authentication;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class GetOrderableBranches : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("customers/{customerId:guid}/stores/{storeId:guid}/orderable-branches", async (
            Guid customerId,
            Guid storeId,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId))
            {
                return Results.Unauthorized();
            }

            bool delegated = VisitorStoreSessionContract.TryRead(claims, out VisitorStoreSession scope)
                && scope.CustomerId == customerId
                && scope.StoreId == storeId;
            Result<OrderableBranchesResponse> result =
                await sender.Send(new GetOrderableBranchesQuery(userId, customerId, storeId, delegated), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerProfileRead)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Customers);
    }
}
