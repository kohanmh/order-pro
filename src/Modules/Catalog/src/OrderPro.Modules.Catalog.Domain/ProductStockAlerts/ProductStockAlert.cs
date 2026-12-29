using OrderPro.Modules.Catalog.Domain.ProductStockAlerts.Events;

namespace OrderPro.Modules.Catalog.Domain.ProductStockAlerts;

public sealed class ProductStockAlert : AggregateRoot<Guid>
{
    private ProductStockAlert()
    {
    }

    private ProductStockAlert(
        Guid id,
        Guid userId,
        Guid customerId,
        Guid storeId,
        Guid vendorProductId,
        DateTime now) : base(id)
    {
        UserId = userId;
        CustomerId = customerId;
        StoreId = storeId;
        VendorProductId = vendorProductId;
        Status = ProductStockAlertStatus.Pending;
        CreatedAtUtc = now;
    }

    public Guid UserId { get; private set; }
    public Guid CustomerId { get; private set; }
    public Guid StoreId { get; private set; }
    public Guid VendorProductId { get; private set; }
    public ProductStockAlertStatus Status { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? NotificationRequestedAtUtc { get; private set; }
    public DateTime? CancelledAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public static Result<ProductStockAlert> Create(
        Guid userId,
        Guid customerId,
        Guid storeId,
        Guid vendorProductId,
        DateTime now)
    {
        if (userId == Guid.Empty || customerId == Guid.Empty || storeId == Guid.Empty
             || vendorProductId == Guid.Empty)
        {
            return Result.Failure<ProductStockAlert>(ProductStockAlertErrors.IdentifiersRequired);
        }

        return new ProductStockAlert(Guid.NewGuid(), userId, customerId, storeId, vendorProductId, now);
    }

    public Result Cancel(DateTime now)
    {
        if (Status != ProductStockAlertStatus.Pending)
        {
            return Result.Failure(ProductStockAlertErrors.NotPending);
        }

        Status = ProductStockAlertStatus.Cancelled;
        CancelledAtUtc = now;
        return Result.Success();
    }

    public Result RequestNotification(DateTime now)
    {
        if (Status != ProductStockAlertStatus.Pending)
        {
            return Result.Failure(ProductStockAlertErrors.NotPending);
        }

        Status = ProductStockAlertStatus.NotificationRequested;
        NotificationRequestedAtUtc = now;
        Raise(new ProductStockAlertTriggeredDomainEvent(Id, now));
        return Result.Success();
    }
}
