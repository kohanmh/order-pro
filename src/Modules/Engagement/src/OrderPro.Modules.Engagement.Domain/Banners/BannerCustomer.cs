using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Domain.Banners;

public sealed class BannerCustomer : Entity
{
    private BannerCustomer()
    {
    }

    public Guid Id { get; private set; }
    public Guid BannerId { get; private set; }
    public Guid CustomerId { get; private set; }

    public Banner Banner { get; private set; } = null!;

    internal static BannerCustomer Create(Guid bannerId, Guid customerId) =>
        new()
        {
            Id = Guid.NewGuid(),
            BannerId = bannerId,
            CustomerId = customerId
        };
}
