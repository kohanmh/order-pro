namespace OrderPro.Modules.Identity.Domain.Users.UserProductCategories;

public interface IUserProductCategoryCommandRepository
{
    Task<IReadOnlyList<Guid>> GetCategoryIdsAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<bool> ExistsAsync(Guid userId, Guid categoryId, CancellationToken cancellationToken = default);
    void Add(UserProductCategory link);
    Task RemoveAsync(Guid userId, Guid categoryId, CancellationToken cancellationToken = default);
}
