

namespace OrderPro.Modules.Ordering.Domain.RouteSettlements;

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
