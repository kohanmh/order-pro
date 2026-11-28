

namespace OrderPro.Modules.Ordering.Application.Settlements;

public sealed record RouteSettlementOutcome(
    Guid ShipmentItemId,
    int DeliveredQuantity,
    int CustomerDamagedQuantity = 0,
    int DamagedReturnQuantity = 0,
    int RefusedQuantity = 0);
