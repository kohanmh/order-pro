using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Identity.Application.Abstractions.Catalog;
using OrderPro.Modules.Identity.Domain.Users;

namespace OrderPro.Modules.Identity.Infrastructure.Catalog;

internal sealed class CatalogCategoryLookup(ICatalogLookupApi catalog, IHttpContextAccessor context) : ICatalogCategoryLookup
{
    public async Task<Result<IReadOnlyList<UserProductCategoryResponse>>> GetByIdsAsync(
        IReadOnlyList<Guid> categoryIds, string accessToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(accessToken) || context.HttpContext is not { User.Identity.IsAuthenticated: true } request
            || !request.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(request.Request.Headers.Authorization.ToString()["Bearer ".Length..].Trim(), accessToken.Trim(), StringComparison.Ordinal))
        {
            return Result.Failure<IReadOnlyList<UserProductCategoryResponse>>(UserErrors.ProductCategoryCatalogUnavailable);
        }

        Result<IReadOnlyList<CatalogLookupCategory>> result = await catalog.LookupCategoriesAsync(categoryIds, cancellationToken);
        return result.IsFailure
            ? Result.Failure<IReadOnlyList<UserProductCategoryResponse>>(UserErrors.ProductCategoryCatalogUnavailable)
            : Result.Success<IReadOnlyList<UserProductCategoryResponse>>([.. result.Value.Select(item =>
                new UserProductCategoryResponse(item.Id, item.Name, item.Parent is null ? null :
                    new UserProductCategoryParentResponse(item.Parent.Id, item.Parent.Name)))]);
    }
}