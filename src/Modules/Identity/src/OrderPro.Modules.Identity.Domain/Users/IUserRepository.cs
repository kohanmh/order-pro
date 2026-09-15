namespace OrderPro.Modules.Identity.Domain.Users;

public interface IUserRepository
{
    Task<User?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    void Insert(User user);
    Task<User?> GetByIdWithRolesAsync(Guid id, CancellationToken cancellationToken);
}