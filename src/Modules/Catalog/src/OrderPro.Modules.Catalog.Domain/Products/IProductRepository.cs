namespace OrderPro.Modules.Catalog.Domain.Products;

public interface IProductRepository
{
    Task<Product?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Product?> GetBySkuAsync(string sku, CancellationToken cancellationToken = default);
    Task<Product?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Product>> GetByIdsForUpdateAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Product>> GetBySkusForUpdateAsync(
        IReadOnlyCollection<string> skus,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<string, Guid>> GetSlugOwnersAsync(
        IReadOnlyCollection<string> slugs,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<string, Guid>> GetSkuOwnersAsync(
        IReadOnlyCollection<string> skus,
        CancellationToken cancellationToken = default);

    void Insert(Product product);
    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> IsActiveAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> AreAllActiveAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);
    Task<bool> IsSlugTakenAsync(string slug, Guid? excludeId, CancellationToken cancellationToken = default);
    Task<bool> IsSkuTakenAsync(string sku, Guid? excludeId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Product>> GetActiveWithoutCategoryAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Product>> GetForSearchRebuildAsync(int limit, CancellationToken cancellationToken = default);
    void SetOriginalRowVersion(Product product, byte[] rowVersion);

    Task<IReadOnlyList<ProductCategoryMembership>> GetCategoryMembershipsByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProductCategoryMembership>> GetCategoryMembershipsByPairsAsync(
        IReadOnlyCollection<(Guid ProductId, Guid CategoryId)> pairs,
        CancellationToken cancellationToken = default);

    Task<IReadOnlySet<Guid>> GetExistingIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    void InsertCategoryMembership(ProductCategoryMembership membership);
    void RemoveCategoryMembership(ProductCategoryMembership membership);

    Task ReplaceCategoryMembershipsAsync(
        Guid productId,
        IReadOnlyList<Guid> categoryIds,
        CancellationToken cancellationToken = default);

    Task ReplaceAudienceRestrictionsAsync(
        Guid productId,
        IReadOnlyList<Guid> customerCategoryIds,
        IReadOnlyList<Guid> storeCategoryIds,
        CancellationToken cancellationToken = default);
}
