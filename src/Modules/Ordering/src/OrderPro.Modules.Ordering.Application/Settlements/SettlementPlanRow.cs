

namespace OrderPro.Modules.Ordering.Application.Settlements;

internal sealed record SettlementPlanRow(
    Guid StopId,
    string StopStatus,
    Guid ShipmentId,
    string ShipmentStatus,
    Guid ShipmentItemId,
    Guid OrderLineId,
    Guid ProductId,
    int LoadedQuantity,
    int? SavedDeliveredQuantity,
    long UnitPriceMinorUnits,
    bool HasSettlement);
