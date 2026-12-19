using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;

namespace OrderPro.Modules.Catalog.Infrastructure.Http.Identity;

internal sealed class RequestCachedUserProductAccess(IdentityProductAccessClient inner) : IUserProductAccess
{
    private readonly Dictionary<Guid, Result<ProductCategoryGrant>> cache = [];

    public async Task<Result<ProductCategoryGrant>> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(userId, out Result<ProductCategoryGrant>? cached))
        {
            return cached;
        }

        Result<ProductCategoryGrant> result = await inner.GetAsync(userId, cancellationToken);
        if (result.IsSuccess)
        {
            cache[userId] = result;
        }

        return result;
    }
}
