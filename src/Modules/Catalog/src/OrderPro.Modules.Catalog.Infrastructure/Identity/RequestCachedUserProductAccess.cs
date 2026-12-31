using OrderPro.Modules.Identity.PublicApi;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;

namespace OrderPro.Modules.Catalog.Infrastructure.Identity;

internal sealed class RequestCachedUserProductAccess(IIdentityCategoryGrantApi identityApi) : IUserProductAccess
{
    private readonly Dictionary<Guid, Result<ProductCategoryGrant>> cache = [];

    public async Task<Result<ProductCategoryGrant>> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (cache.TryGetValue(userId, out Result<ProductCategoryGrant>? cached))
        {
            return cached;
        }

        Result<IdentityProductCategoryGrant> result =
            await identityApi.GetUserProductCategoryGrantAsync(userId, cancellationToken);
        if (result.IsFailure)
        {
            return Result.Failure<ProductCategoryGrant>(result.Error);
        }

        var grant = new ProductCategoryGrant(result.Value.Restricted, result.Value.CategoryIds);
        var resolved = Result.Success(grant);
        cache[userId] = resolved;
        return resolved;
    }
}
