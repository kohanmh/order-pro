using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Abstractions.Catalog;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUserProductCategories;
using MediatR;
using Microsoft.AspNetCore.Http;

namespace OrderPro.Modules.Identity.Presentation.Users;

internal sealed class GetUserProductCategories : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapUserApi().MapGet("{id:guid}/product-categories", async (
            Guid id,
            string? searchTerm,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<UserProductCategoryResponse>> result = await sender.Send(
                new GetUserProductCategoryDetailsQuery(id, Bearer(httpContext), searchTerm ?? string.Empty),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        });
    }

    private static string Bearer(HttpContext httpContext)
    {
        string raw = httpContext.Request.Headers.Authorization.ToString();
        const string prefix = "Bearer ";
        return raw.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? raw[prefix.Length..].Trim()
            : raw.Trim();
    }
}
