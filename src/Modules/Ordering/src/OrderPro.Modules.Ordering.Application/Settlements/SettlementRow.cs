
using OrderPro.Modules.Ordering.Domain.Orders.OrderLines;
using OrderPro.Modules.Ordering.Domain.RouteStops;
using OrderPro.Modules.Ordering.Domain.Shipments;
using OrderPro.Modules.Ordering.Domain.Shipments.ShipmentItems;

namespace OrderPro.Modules.Ordering.Application.Settlements;

internal sealed record SettlementRow(RouteStop Stop, Shipment Shipment, ShipmentItem Item, OrderLine Line);
