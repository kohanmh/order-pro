using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using System.Security.Claims;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.Products.Queries.SearchProducts;
using OrderPro.Modules.FieldSales.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Presentation.Products;

internal sealed class SearchProducts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/products/search", async (
            [AsParameters] Request request,
            ClaimsPrincipal claims,
            IFieldSalesApi fieldSalesApi,
            IPricingQueryApi pricingApi,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId))
            {
                return Results.Unauthorized();
            }

            Result<FieldSalesVisitorScope?> visitorScope = await VisitorCatalogScope.ResolveAsync(
                claims,
                fieldSalesApi,
                pricingApi,
                cancellationToken);
            if (visitorScope.IsFailure)
            {
                return ApiResults.Problem(visitorScope);
            }

            var query = new SearchProductsQuery(
                request.Q ?? "",
                request.All,
                request.Limit ?? 20,
                request.Cursor,
                userId,
                visitorScope.Value is { Restricted: true } restricted
                    ? restricted.ProductIds
                    : null,
                request.VendorId,
                request.BrandId,
                request.CategoryId);
            Result<SearchProductsResponse> result = await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerCatalogRead)
        .HasApiVersion(ApiVersions.V1)
        .Produces<Result<SearchProductsResponse>>(StatusCodes.Status200OK, "application/json")
        .WithTags(Tags.Products);
    }
    internal sealed record Request(
     string? Q = null,
     bool All = false,
     int? Limit = null,
     string? Cursor = null,
     Guid? VendorId = null,
     Guid? BrandId = null,
     Guid? CategoryId = null);
}
