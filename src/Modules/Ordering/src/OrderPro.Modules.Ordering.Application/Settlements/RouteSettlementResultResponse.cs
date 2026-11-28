

namespace OrderPro.Modules.Ordering.Application.Settlements;

public sealed record RouteSettlementResultResponse(
    Guid RouteId,
    int SettledShipments,
    int ReturnedQuantity,
    int QuarantinedQuantity,
    int ChargedQuantity,
    bool AlreadyComplete,
    IReadOnlyList<RouteSettlementPlanLineResponse> Lines);
