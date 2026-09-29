using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Domain.Products;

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
            return Result.Failure<HashSet<Guid>?>(grant.Error);
        }

        if (!grant.Value.Restricted)
        {
            return Result.Success<HashSet<Guid>?>(null);
        }

        const string sql = "SELECT Id, ParentId, Slug FROM [catalog].Categories";
        List<CategoryTreeRow> tree = (await connection.QueryAsync<CategoryTreeRow>(sql)).AsList();
        return Result.Success<HashSet<Guid>?>(Expand(tree, grant.Value.Roots));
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

    private static HashSet<Guid> Expand(IReadOnlyList<CategoryTreeRow> categories, IReadOnlyList<Guid> roots)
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
