using OrderPro.Modules.Identity.Domain.Users.UserProductCategories;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.Infrastructure.Users.Repositories;

internal sealed class UserProductCategoryRepository(IdentityDbContext context) : IUserProductCategoryRepository
{
    public async Task<IReadOnlyList<Guid>> GetCategoryIdsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return await context.UserProductCategories
            .Where(link => link.UserId == userId)
            .Select(link => link.CategoryId)
            .ToListAsync(cancellationToken);
    }

    public Task<bool> ExistsAsync(Guid userId, Guid categoryId, CancellationToken cancellationToken = default)
    {
        return context.UserProductCategories.AnyAsync(
            link => link.UserId == userId && link.CategoryId == categoryId,
            cancellationToken);
    }

    public void Add(UserProductCategory link) => context.UserProductCategories.Add(link);

    public async Task RemoveAsync(Guid userId, Guid categoryId, CancellationToken cancellationToken = default)
    {
        UserProductCategory? link = await context.UserProductCategories
            .FirstOrDefaultAsync(
                item => item.UserId == userId && item.CategoryId == categoryId,
                cancellationToken);
        if (link is not null)
        {
            context.UserProductCategories.Remove(link);
        }
    }
}
