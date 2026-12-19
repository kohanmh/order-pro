using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Customers.Application.Stores.Queries.SearchStores;

namespace OrderPro.Modules.Customers.Presentation.Stores;

internal sealed class SearchStores : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapStoreApi().MapGet("search", async (
            [AsParameters] Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId))
            {
                return Results.Unauthorized();
            }

            var query = new SearchStoresQuery(
                request.Q ?? "",
                request.All,
                request.Limit ?? 20,
                request.Cursor,
                userId,
                request.CustomerId);
            Result<SearchStoresResponse> result = await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .Produces<Result<SearchStoresResponse>>(StatusCodes.Status200OK, "application/json");
    }

    internal sealed record Request(
        string? Q = null,
        bool All = false,
        int? Limit = null,
        string? Cursor = null,
        Guid? CustomerId = null);
}
