using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal static class UserCategoryScope
{
    public static async Task<Result<HashSet<Guid>?>> ExpandAsync(
        IUserProductAccess access,
        DbConnection connection,
        Guid userId,
        CancellationToken cancellationToken)
    {
        if (userId == Guid.Empty)
        {
            return Result.Success<HashSet<Guid>?>(null);
        }

        Result<ProductCategoryGrant> grant = await access.GetAsync(userId, cancellationToken);
        if (grant.IsFailure)
        {
            return Result.Success<HashSet<Guid>?>([]);
        }

        if (!grant.Value.Restricted)
        {
            return Result.Success<HashSet<Guid>?>(null);
        }

        return await ExpandRestrictedAsync(connection, grant.Value.Roots, cancellationToken);
    }

    public static async Task<Result<HashSet<Guid>?>> ExpandAsync(
        IIdentityApi identityApi,
        DbConnection connection,
        Guid userId,
        CancellationToken cancellationToken,
        IReadOnlyList<CategoryTreeRow>? categoryTree = null)
    {
        if (userId == Guid.Empty)
        {
            return Result.Success<HashSet<Guid>?>(null);
        }

        IdentityProductCategoryGrant grant =
            await identityApi.GetUserProductCategoryGrantAsync(userId, cancellationToken);
        if (!grant.Restricted)
        {
            return Result.Success<HashSet<Guid>?>(null);
        }

        return categoryTree is null
            ? await ExpandRestrictedAsync(connection, grant.CategoryIds, cancellationToken)
            : Result.Success<HashSet<Guid>?>(Expand(categoryTree, grant.CategoryIds));
    }

    private static async Task<Result<HashSet<Guid>?>> ExpandRestrictedAsync(
        DbConnection connection,
        IReadOnlyList<Guid> roots,
        CancellationToken cancellationToken = default)
    {
        const string sql = "SELECT Id, ParentId, Slug, IsActive FROM [catalog].Categories";
        List<CategoryTreeRow> tree = (await connection.QueryAsync<CategoryTreeRow>(new CommandDefinition(sql, cancellationToken: cancellationToken))).AsList();
        return Result.Success<HashSet<Guid>?>(Expand(tree, roots));
    }

    public static bool Allows(HashSet<Guid>? allowed, IEnumerable<Guid> productCategoryIds)
    {
        if (allowed is null)
        {
            return true;
        }

        foreach (Guid categoryId in productCategoryIds)
        {
            if (allowed.Contains(categoryId))
            {
                return true;
            }
        }

        return false;
    }

    internal static HashSet<Guid> Expand(IReadOnlyList<CategoryTreeRow> categories, IReadOnlyList<Guid> roots)
    {
        var result = new HashSet<Guid>();
        foreach (Guid root in roots)
        {
            result.Add(root);
        }

        while (true)
        {
            int added = 0;
            foreach (CategoryTreeRow category in categories)
            {
                if (category.ParentId.HasValue && result.Contains(category.ParentId.Value) && result.Add(category.Id))
                {
                    added++;
                }
            }

            if (added == 0)
            {
                return result;
            }
        }
    }
}
