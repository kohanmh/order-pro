using System.Security.Claims;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoresByIds;

namespace OrderPro.Modules.Customers.Presentation.Stores;

internal sealed class GetStoresByIds : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapStoreApi().MapPost("by-ids", async (
            Request request,
            ClaimsPrincipal principal,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(principal, out Guid userId))
            {
                return Results.Unauthorized();
            }

            Result<IReadOnlyList<StoreNameResponse>> result =
                await sender.Send(new GetStoresByIdsQuery(request.Ids ?? []) { CallerId = userId }, cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        });
    }

    internal sealed class Request
    {
        public IReadOnlyList<Guid>? Ids { get; init; }
    }
}
