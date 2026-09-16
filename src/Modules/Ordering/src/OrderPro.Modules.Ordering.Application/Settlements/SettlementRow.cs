using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Routing;
using OrderPro.Modules.Ordering.Domain.Shipments;

namespace OrderPro.Modules.Ordering.Application.Settlements;

internal sealed record SettlementRow(RouteStop Stop, Shipment Shipment, ShipmentItem Item, OrderLine Line);
