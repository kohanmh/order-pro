using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.Infrastructure.Users;

internal sealed class UserRepository(IdentityDbContext context) : IUserRepository
{
    public async Task<User?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await context.Users.FindAsync([id], cancellationToken);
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
}
