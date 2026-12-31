using OrderPro.Modules.Identity.Domain.Users.UserProductCategories;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.Infrastructure.Users.Repositories;

internal sealed class UserCommandRepository(CommandRepositoryContext<IdentityDbContext> session) : GenericCommandRepository<User, Guid, IdentityDbContext>(session), IUserCommandRepository, IUserProductCategoryCommandRepository
{

    public async Task<IReadOnlyList<User>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await LoadAsync(user => ids.Contains(user.Id), cancellationToken);
    }


    public async Task<User?> GetByIdWithRolesAsync(Guid id, CancellationToken cancellationToken)
    {
        return await LoadWithAsync(u => u.Id == id, u => u.Roles, cancellationToken);
    }

    public async Task<bool> IsEmailTakenAsync(string email, Guid? excludeUserId = null, CancellationToken cancellationToken = default)
    {
        return await ExistsAsync(u => EF.Functions.Like(u.Email, email) && (excludeUserId == null || u.Id != excludeUserId), cancellationToken);
    }

    public async Task<bool> IsMobileTakenAsync(string mobile, Guid? excludeUserId = null, CancellationToken cancellationToken = default)
    {
        return await ExistsAsync(u => u.Mobile == mobile && (excludeUserId == null || u.Id != excludeUserId), cancellationToken);
    }

    public async Task<bool> IsUsernameTakenAsync(string username, Guid? excludeUserId = null, CancellationToken cancellationToken = default)
    {
        return await ExistsAsync(u => u.Username == username && (excludeUserId == null || u.Id != excludeUserId), cancellationToken);
    }

    public Task<User?> GetByMobileAsync(string mobile, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<User>(user => user.Mobile == mobile, cancellationToken);

    public Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<User>(
            user => user.Username == username || user.Email == username,
            cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetCategoryIdsAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await ProjectRelatedAsync<UserProductCategory, Guid>(link => link.UserId == userId, link => link.CategoryId, cancellationToken);

    public Task<bool> ExistsAsync(Guid userId, Guid categoryId, CancellationToken cancellationToken = default) =>
        ExistsRelatedAsync<UserProductCategory>(link => link.UserId == userId && link.CategoryId == categoryId, cancellationToken);

    public void Add(UserProductCategory link) => AddRelated(link);

    public async Task RemoveAsync(Guid userId, Guid categoryId, CancellationToken cancellationToken = default)
    {
        UserProductCategory? link = await FirstRelatedAsync<UserProductCategory>(
            item => item.UserId == userId && item.CategoryId == categoryId, cancellationToken);
        if (link is not null)
        {
            RemoveRelated(link);
        }
    }
}
