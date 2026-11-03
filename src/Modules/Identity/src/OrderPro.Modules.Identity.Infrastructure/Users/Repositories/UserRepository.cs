using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.Repositories;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.Infrastructure.Users.Repositories;

internal sealed class UserRepository(IdentityDbContext context) : IUserRepository
{
    public async Task<User?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await context.Users.FindAsync([id], cancellationToken);
    }

    public async Task<IReadOnlyList<User>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await context.Users.Where(user => ids.Contains(user.Id)).ToListAsync(cancellationToken);
    }

    public void Insert(User user)
    {
        context.Users.Add(user);
    }

    public async Task<User?> GetByIdWithRolesAsync(Guid id, CancellationToken cancellationToken)
    {
        return await context.Users
            .Include(u => u.Roles)
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
    }

    public async Task<bool> IsEmailTakenAsync(string email, Guid? excludeUserId = null, CancellationToken cancellationToken = default)
    {
        return await context.Users
            .AnyAsync(u => EF.Functions.Like(u.Email, email) && (excludeUserId == null || u.Id != excludeUserId), cancellationToken);
    }

    public async Task<bool> IsMobileTakenAsync(string mobile, Guid? excludeUserId = null, CancellationToken cancellationToken = default)
    {
        return await context.Users
            .AnyAsync(u => u.Mobile == mobile && (excludeUserId == null || u.Id != excludeUserId), cancellationToken);
    }

    public async Task<bool> IsUsernameTakenAsync(string username, Guid? excludeUserId = null, CancellationToken cancellationToken = default)
    {
        return await context.Users
            .AnyAsync(u => u.Username == username && (excludeUserId == null || u.Id != excludeUserId), cancellationToken);
    }

    public Task<User?> GetByMobileAsync(string mobile, CancellationToken cancellationToken = default) =>
        context.Users.FirstOrDefaultAsync(user => user.Mobile == mobile, cancellationToken);

    public Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken = default) =>
        context.Users.FirstOrDefaultAsync(
            user => user.Username == username || user.Email == username,
            cancellationToken);
}
