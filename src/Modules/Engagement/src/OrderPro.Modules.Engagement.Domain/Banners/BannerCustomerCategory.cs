using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Domain.Banners;

public sealed class BannerCustomerCategory : Entity
{
    private BannerCustomerCategory()
    {
    }

    public Guid Id { get; private set; }
    public Guid BannerId { get; private set; }
    public Guid CustomerCategoryId { get; private set; }

    public Banner Banner { get; private set; } = null!;

    internal static BannerCustomerCategory Create(Guid bannerId, Guid customerCategoryId) =>
        new()
        {
            Id = Guid.NewGuid(),
            BannerId = bannerId,
            CustomerCategoryId = customerCategoryId
        };
}
