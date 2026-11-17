using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Domain.Banners;

public interface IBannerRepository
{
    Task<Banner?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    void Insert(Banner banner);

    void Delete(Banner banner);

    void SetOriginalRowVersion(Banner banner, byte[] rowVersion);

    Result ReplaceAudience(
        Banner banner,
        IReadOnlyList<Guid> customerIds,
        IReadOnlyList<Guid> customerCategoryIds);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);
}
