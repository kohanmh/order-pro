using MediatR;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUserProductCategories;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.Identity.Infrastructure.PublicApi;

internal sealed class IdentityApi(ISender sender, ILogger<IdentityApi> logger) : IIdentityApi
{
    public async Task<IdentityProductCategoryGrant> GetUserProductCategoryGrantAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            return new IdentityProductCategoryGrant(false, []);
        }

        Result<IReadOnlyList<Guid>> result = await sender.Send(
            new GetUserProductCategoriesQuery(userId),
            cancellationToken);
        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "IdentityApi GetUserProductCategoryGrantAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            // Match internal HTTP contract: failure means restricted with no roots.
            return new IdentityProductCategoryGrant(true, []);
        }

        Guid[] ids = [.. result.Value.Where(id => id != Guid.Empty).Distinct()];
        return new IdentityProductCategoryGrant(ids.Length > 0, ids);
    }
}
