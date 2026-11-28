using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain.SalesRoutes;

public sealed class AssistedOrder : Entity
{
    private AssistedOrder()
    {
    }

    private AssistedOrder(
        Guid id,
        Guid visitId,
        Guid customerId,
        Guid storeId,
        Guid visitorId,
        string clientOperationId,
        DateTime createdAtUtc)
        : base(id)
    {
        VisitId = visitId;
        CustomerId = customerId;
        StoreId = storeId;
        VisitorId = visitorId;
        ClientOperationId = clientOperationId;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid VisitId { get; private set; }
    public Guid CustomerId { get; private set; }
    public Guid StoreId { get; private set; }
    public Guid VisitorId { get; private set; }
    public string ClientOperationId { get; private set; } = null!;
    public string Status { get; private set; } = "submitted";
    public DateTime CreatedAtUtc { get; private set; }

    public RouteVisit Visit { get; private set; } = null!;

    public static Result<AssistedOrder> Submit(
        Guid visitId,
        Guid customerId,
        Guid storeId,
        Guid visitorId,
        string key,
        DateTime now)
    {
        Result<string> clientKey = FieldSalesText.Required(key, 160, SalesRouteErrors.InvalidText);
        if (clientKey.IsFailure)
        {
            return Result.Failure<AssistedOrder>(clientKey.Error);
        }

        return new AssistedOrder(
            Guid.NewGuid(),
            visitId,
            customerId,
            storeId,
            visitorId,
            clientKey.Value,
            now);
    }
}
