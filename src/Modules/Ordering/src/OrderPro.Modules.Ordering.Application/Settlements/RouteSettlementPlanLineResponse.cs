

namespace OrderPro.Modules.Ordering.Application.Settlements;

public sealed record RouteSettlementPlanLineResponse(
    Guid StopId,
    Guid ShipmentId,
    Guid ShipmentItemId,
    Guid OrderLineId,
    Guid ProductId,
    int LoadedQuantity,
    int DeliveredQuantity,
    int OffVanQuantity,
    long UnitPriceMinorUnits,
    bool Settled);
