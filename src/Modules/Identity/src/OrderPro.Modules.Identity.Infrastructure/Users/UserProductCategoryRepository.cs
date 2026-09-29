using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.Infrastructure.Users;

internal sealed class UserProductCategoryRepository(IdentityDbContext context) : IUserProductCategoryRepository
{
    public async Task<IReadOnlyList<Guid>> GetCategoryIdsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return await context.UserProductCategories
            .Where(link => link.UserId == userId)
            .Select(link => link.CategoryId)
            .ToListAsync(cancellationToken);
    }

    public async Task ReplaceAsync(Guid userId, IReadOnlyList<Guid> categoryIds, CancellationToken cancellationToken = default)
    {
        List<UserProductCategory> existing = await context.UserProductCategories
            .Where(link => link.UserId == userId)
            .ToListAsync(cancellationToken);
        context.UserProductCategories.RemoveRange(existing);
        foreach (Guid categoryId in categoryIds.Where(id => id != Guid.Empty).Distinct())
        {
            context.UserProductCategories.Add(UserProductCategory.Create(userId, categoryId));
        }
    }
}
