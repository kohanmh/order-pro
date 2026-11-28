namespace OrderPro.Modules.Pricing.Domain.VendorPriceHistories;

public interface IVendorPriceHistoryRepository
{
    void Insert(VendorPriceHistory history);
}
