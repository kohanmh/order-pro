using System.Security.Claims;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleCustomers;

namespace OrderPro.Modules.Customers.Presentation.Me;

internal sealed class GetAccessibleCustomers : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("me/customers", async (
            string? searchTerm,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId))
            {
                return Results.Unauthorized();
            }

            Result<IReadOnlyList<AccessibleCustomerResponse>> result =
                await sender.Send(new GetAccessibleCustomersQuery(userId, searchTerm ?? ""), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerProfileRead)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Me);
    }
}
