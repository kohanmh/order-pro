namespace OrderPro.Modules.Identity.Domain.Users;

public interface IUserProductCategoryRepository
{
    Task<IReadOnlyList<Guid>> GetCategoryIdsAsync(Guid userId, CancellationToken cancellationToken = default);
    Task ReplaceAsync(Guid userId, IReadOnlyList<Guid> categoryIds, CancellationToken cancellationToken = default);
}
