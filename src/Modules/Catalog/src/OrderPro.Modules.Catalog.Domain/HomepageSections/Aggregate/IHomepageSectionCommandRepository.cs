namespace OrderPro.Modules.Catalog.Domain.HomepageSections;

public interface IHomepageSectionCommandRepository : IGenericCommandRepository<HomepageSection, Guid>
{
    Task<HomepageSection?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default);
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
