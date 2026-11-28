namespace OrderPro.Modules.Catalog.Domain.HomepageSections;

public interface IHomepageSectionRepository
{
    Task<HomepageSection?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<HomepageSection?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default);
    void Insert(HomepageSection section);
    void Delete(HomepageSection section);
    void SetOriginalRowVersion(HomepageSection section, byte[] rowVersion);

    Task ReplaceProductsAsync(
        Guid sectionId,
        IReadOnlyList<(Guid ProductId, int SortOrder)> products,
        CancellationToken cancellationToken = default);

    Task ReplaceAudienceRestrictionsAsync(
        Guid sectionId,
        IReadOnlyList<Guid> customerIds,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        CancellationToken cancellationToken = default);
}
