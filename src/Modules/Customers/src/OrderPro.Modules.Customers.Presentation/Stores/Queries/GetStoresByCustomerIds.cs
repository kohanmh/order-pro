using System.Security.Claims;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoresByCustomerIds;

namespace OrderPro.Modules.Customers.Presentation.Stores;

internal sealed class GetStoresByCustomerIds : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapStoreApi().MapPost("by-customer-ids", async (
            Request request,
            ClaimsPrincipal principal,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(principal, out Guid userId))
            {
                return Results.Unauthorized();
            }

            Result<IReadOnlyList<CustomerStoresResponse>> result =
                await sender.Send(new GetStoresByCustomerIdsQuery(request.CustomerIds ?? []) { CallerId = userId }, cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        });
    }

    internal sealed class Request
    {
        public IReadOnlyList<Guid>? CustomerIds { get; init; }
    }
}
