
using OrderPro.Modules.Engagement.Domain.Banners;
namespace OrderPro.Modules.Engagement.Domain.Banners.BannerCustomers;

public sealed class BannerCustomer : Entity<Guid>
{
    private BannerCustomer()
    {
    }

    private BannerCustomer(Guid id, Guid bannerId, Guid customerId)
        : base(id)
    {
        BannerId = bannerId;
        CustomerId = customerId;
    }

    public Guid BannerId { get; private set; }
    public Guid CustomerId { get; private set; }

    public Banner Banner { get; private set; } = null!;

    internal static BannerCustomer Create(Guid bannerId, Guid customerId) =>
        new(Guid.NewGuid(), bannerId, customerId);
}
