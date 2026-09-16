using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Domain.Routing;
using OrderPro.Modules.Ordering.Domain.Shipments;

namespace OrderPro.Modules.Ordering.Domain.Settlements;

public static class SettlementErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("Settlements.IdentifiersRequired", "Settlement identifiers are required");

    public static readonly Error OutcomeInconsistent =
        Error.Problem("Settlements.OutcomeInconsistent", "settlement_outcome_inconsistent");

    public static readonly Error NegativeQuantities =
        Error.Problem("Settlements.NegativeQuantities", "Settlement quantities cannot be negative");

    public static readonly Error ExceedsLoaded =
        Error.Problem("Settlements.ExceedsLoaded", "settlement_exceeds_loaded_quantity");

    public static readonly Error InvalidLineOutcome =
        Error.Problem("Settlements.InvalidLineOutcome", "order_line_settlement_outcome_invalid");

    public static readonly Error ActorRequired =
        Error.Problem("Settlements.ActorRequired", "Settlement actor is required.");

    public static readonly Error OutcomesInvalid =
        Error.Problem("Settlements.OutcomesInvalid", "Settlement outcomes are invalid.");

    public static readonly Error OutcomeNotOnRoute =
        Error.Problem("Settlements.OutcomeNotOnRoute", "Settlement outcome does not belong to a shipped item on this route.");

    public static readonly Error CustomerDamageExceedsDelivered =
        Error.Problem("Settlements.CustomerDamageExceedsDelivered", "settlement_customer_damage_exceeds_delivered");
}

public sealed record RouteSettlementSplit(int Delivered, int SellableReturn, int DamagedReturn, int Refused)
{
    public int Accounted => checked(Delivered + SellableReturn + DamagedReturn + Refused);

    public static Result<RouteSettlementSplit> Create(
        int loaded,
        int delivered,
        int sellableReturn,
        int damagedReturn,
        int refused)
    {
        if (loaded < 0 || delivered < 0 || sellableReturn < 0 || damagedReturn < 0 || refused < 0)
        {
            return Result.Failure<RouteSettlementSplit>(SettlementErrors.NegativeQuantities);
        }

        var result = new RouteSettlementSplit(delivered, sellableReturn, damagedReturn, refused);
        if (result.Accounted > loaded)
        {
            return Result.Failure<RouteSettlementSplit>(SettlementErrors.ExceedsLoaded);
        }

        return result with { SellableReturn = sellableReturn + loaded - result.Accounted };
    }
}

public sealed class RouteSettlementLine
{
    private RouteSettlementLine()
    {
    }

    public Guid Id { get; private set; }
    public Guid RouteId { get; private set; }
    public Guid ShipmentItemId { get; private set; }
    public Guid OrderLineId { get; private set; }
    public int LoadedQuantity { get; private set; }
    public int DeliveredQuantity { get; private set; }
    public int CustomerDamagedQuantity { get; private set; }
    public int SellableReturnQuantity { get; private set; }
    public int DamagedReturnQuantity { get; private set; }
    public int RefusedQuantity { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public DeliveryRoute Route { get; private set; } = null!;
    public ShipmentItem ShipmentItem { get; private set; } = null!;

    public static Result<RouteSettlementLine> Record(
        Guid routeId,
        Guid shipmentItemId,
        Guid orderLineId,
        int loaded,
        RouteSettlementSplit split,
        int customerDamaged,
        DateTime now)
    {
        if (routeId == Guid.Empty || shipmentItemId == Guid.Empty || orderLineId == Guid.Empty)
        {
            return Result.Failure<RouteSettlementLine>(SettlementErrors.IdentifiersRequired);
        }

        if (customerDamaged < 0 || customerDamaged > split.Delivered || split.Accounted != loaded)
        {
            return Result.Failure<RouteSettlementLine>(SettlementErrors.OutcomeInconsistent);
        }

        return new RouteSettlementLine
        {
            Id = Guid.NewGuid(),
            RouteId = routeId,
            ShipmentItemId = shipmentItemId,
            OrderLineId = orderLineId,
            LoadedQuantity = loaded,
            DeliveredQuantity = split.Delivered,
            CustomerDamagedQuantity = customerDamaged,
            SellableReturnQuantity = split.SellableReturn,
            DamagedReturnQuantity = split.DamagedReturn,
            RefusedQuantity = split.Refused,
            CreatedAtUtc = now
        };
    }
}

public static class RouteSettlementDefaults
{
    public static Result<int> Delivered(int loaded, RouteStopStatus stopStatus)
    {
        if (loaded < 0)
        {
            return Result.Failure<int>(SettlementErrors.NegativeQuantities);
        }

        return stopStatus == RouteStopStatus.Delivered ? loaded : 0;
    }
}

public sealed record OrderLineSettlementTotals(int Delivered, int Fulfilled, int Damaged, int Backordered);

public static class OrderLineSettlementRollup
{
    public static Result<OrderLineSettlementTotals> Calculate(
        int ordered,
        IEnumerable<(int Delivered, int Damaged)> outcomes)
    {
        if (ordered < 0)
        {
            return Result.Failure<OrderLineSettlementTotals>(SettlementErrors.NegativeQuantities);
        }

        (int Delivered, int Damaged)[] rows = outcomes.ToArray();
        if (rows.Any(x => x.Delivered < 0 || x.Damaged < 0 || x.Damaged > x.Delivered))
        {
            return Result.Failure<OrderLineSettlementTotals>(SettlementErrors.InvalidLineOutcome);
        }

        int delivered = Math.Min(ordered, rows.Sum(x => x.Delivered));
        int damaged = Math.Min(delivered, rows.Sum(x => x.Damaged));
        return new OrderLineSettlementTotals(delivered, delivered - damaged, damaged, ordered - delivered);
    }
}
