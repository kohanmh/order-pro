
using OrderPro.Modules.Engagement.Domain.Banners;
namespace OrderPro.Modules.Engagement.Domain.Banners.BannerCustomerCategories;

public sealed class BannerCustomerCategory : Entity<Guid>
{
    private BannerCustomerCategory()
    {
    }

    private BannerCustomerCategory(Guid id, Guid bannerId, Guid customerCategoryId)
        : base(id)
    {
        BannerId = bannerId;
        CustomerCategoryId = customerCategoryId;
    }

    public Guid BannerId { get; private set; }
    public Guid CustomerCategoryId { get; private set; }

    public Banner Banner { get; private set; } = null!;

    internal static BannerCustomerCategory Create(Guid bannerId, Guid customerCategoryId) =>
        new(Guid.NewGuid(), bannerId, customerCategoryId);
}
