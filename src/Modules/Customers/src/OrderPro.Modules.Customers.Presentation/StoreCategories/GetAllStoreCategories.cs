using System.Security.Claims;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.StoreCategories.Queries.GetAll;

namespace OrderPro.Modules.Customers.Presentation.StoreCategories;

internal sealed class GetAllStoreCategories : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("store-categories/all", async (
            [AsParameters] Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out _))
            {
                return Results.Unauthorized();
            }

            var query = new GetAllStoreCategoriesQuery(
                string.IsNullOrWhiteSpace(request.SearchTerm) ? request.Q ?? "" : request.SearchTerm,
                request.All,
                request.Limit ?? 20,
                request.Cursor);
            Result<StoreCategorySearchResponse> result = await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.MasterData)
        .HasApiVersion(ApiVersions.V1)
        .Produces<Result<StoreCategorySearchResponse>>(StatusCodes.Status200OK, "application/json")
        .WithTags(Tags.StoreCategories);
    }

    internal sealed record Request(
        string? Q = null,
        string? SearchTerm = null,
        bool All = false,
        int? Limit = null,
        string? Cursor = null);
}
