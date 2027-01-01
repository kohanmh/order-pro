using OrderPro.BuildingBlocks.Application.Composition;
using System.Globalization;
using MediatR;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.Settings.Get;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUserProductCategories;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUsersByIds;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUser;
using OrderPro.Modules.Identity.Application.Users.Queries.SearchUserIds;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.Identity.Application.Users.PublicApi;

[ModulePublicApi(typeof(IIdentityCategoryGrantApi))]
internal sealed class IdentityCategoryGrantApi(ISender sender, ILogger<IdentityCategoryGrantApi> logger) : IIdentityCategoryGrantApi
{
    public async Task<Result<IdentityProductCategoryGrant>> GetUserProductCategoryGrantAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (userId == Guid.Empty)
        {
            return Result.Failure<IdentityProductCategoryGrant>(Error.Unauthorized(
                "Identity.ProductCategoryUserRequired", "A user identity is required."));
        }

        Result<IReadOnlyList<Guid>> result = await sender.Send(
            new GetUserProductCategoriesQuery(userId), cancellationToken);
        if (result.IsFailure)
        {
            logger.LogWarning("Identity product category grant failed: {ErrorCode}", result.Error.Code);
            return Result.Failure<IdentityProductCategoryGrant>(result.Error);
        }

        // Match the existing endpoint: a successful lookup without assignments is unrestricted.
        // An invalid assignment must not turn a restricted response into unrestricted access.
        IReadOnlyList<Guid> assigned = result.Value;
        Guid[] ids = [.. assigned.Where(id => id != Guid.Empty).Distinct()];
        return new IdentityProductCategoryGrant(assigned.Count > 0, ids);
    }

}
