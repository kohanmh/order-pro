namespace OrderPro.Modules.MarketingIntel.Application.Abstractions.Inventory;

public enum InventoryStockStatus
{
    ConditionOff = 0,
    Confirmed = 1,
    Insufficient = 2,
    Unknown = 3,
    Unauthorized = 4
}

public sealed record InventoryStockCheck(InventoryStockStatus Status, string PublicReason)
{
    public bool AllowsSend => Status is InventoryStockStatus.ConditionOff or InventoryStockStatus.Confirmed;
}

public interface IInventoryStockClient
{
    Task<InventoryStockCheck> CheckAsync(Guid? productId, CancellationToken cancellationToken);
}
