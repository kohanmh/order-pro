
namespace OrderPro.Modules.Engagement.Domain.Banners;

public interface IBannerCommandRepository : IGenericCommandRepository<Banner, Guid>
{

    void SetOriginalRowVersion(Banner banner, byte[] rowVersion);

    Result ReplaceAudience(
        Banner banner,
        IReadOnlyList<Guid> customerIds,
        IReadOnlyList<Guid> customerCategoryIds);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);
}
