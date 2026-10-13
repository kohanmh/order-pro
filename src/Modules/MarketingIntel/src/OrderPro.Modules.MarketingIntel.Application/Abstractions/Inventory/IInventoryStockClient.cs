namespace OrderPro.Modules.MarketingIntel.Application.Abstractions.Inventory;

public interface IInventoryStockClient
{
    Task<bool> IsInStockAsync(Guid? productId, CancellationToken cancellationToken);
}
