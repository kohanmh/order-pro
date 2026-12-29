using System.Security.Claims;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomersByIds;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class GetCustomersByIds : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("customers/by-ids", async (
            Request request,
            ClaimsPrincipal principal,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(principal, out Guid userId))
            {
                return Results.Unauthorized();
            }

            Result<IReadOnlyList<CustomerNameResponse>> result =
                await sender.Send(new GetCustomersByIdsQuery(request.Ids ?? []) { CallerId = userId }, cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Customers);
    }

    internal sealed record Request(IReadOnlyList<Guid>? Ids);
}
