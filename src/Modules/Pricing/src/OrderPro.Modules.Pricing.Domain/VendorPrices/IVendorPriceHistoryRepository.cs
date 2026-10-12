namespace OrderPro.Modules.Pricing.Domain.VendorPrices;

public interface IVendorPriceHistoryRepository
{
    void Insert(VendorPriceHistory history);
}
