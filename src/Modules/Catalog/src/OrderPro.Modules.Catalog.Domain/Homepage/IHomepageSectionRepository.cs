namespace OrderPro.Modules.Catalog.Domain.Homepage;

public interface IHomepageSectionRepository
{
    Task<HomepageSection?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<HomepageSection?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default);
    void Insert(HomepageSection section);
    void SetOriginalRowVersion(HomepageSection section, byte[] rowVersion);
}
